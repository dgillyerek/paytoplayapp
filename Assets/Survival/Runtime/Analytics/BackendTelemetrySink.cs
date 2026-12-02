#nullable enable
using System;
using System.Collections.Generic;
using Survival.Domain.Alliance;
using Survival.Domain.Campaign;
using Survival.Domain.Kids;

namespace Survival.Domain.Analytics
{
    /// <summary>
    /// First-party telemetry sink that batches schema-validated funnel events and managed crashes to the existing
    /// alliance Neon backend (<c>/v1/telemetry/events</c> and <c>/v1/telemetry/crashes</c>). Buffers in memory while
    /// unsigned-in or offline, retries transient failures, drops permanent 4xx errors, and clears all queues on 403.
    /// </summary>
    public sealed class BackendTelemetrySink : ITelemetrySink
    {
        public const string VendorId = "first_party";
        public const string EventsPath = "/v1/telemetry/events";
        public const string CrashesPath = "/v1/telemetry/crashes";

        private sealed class QueuedEvent
        {
            public readonly string Name;
            public readonly Dictionary<string, string>? Props;
            public readonly long Ts;

            public QueuedEvent(string name, Dictionary<string, string>? props, long ts)
            {
                Name = name;
                Props = props;
                Ts = ts;
            }
        }

        private sealed class QueuedCrash
        {
            public readonly string Type;
            public readonly string Message;
            public readonly string Stack;
            public readonly long Ts;

            public QueuedCrash(string type, string message, string stack, long ts)
            {
                Type = type;
                Message = message;
                Stack = stack;
                Ts = ts;
            }
        }

        private readonly IAllianceTransport _http;
        private readonly Func<string?> _token;
        private readonly Func<long> _utcNowSeconds;
        private readonly string _appVersion;
        private readonly string _platform;
        private readonly string _locale;
        private readonly int _maxBatchSize;
        private readonly int _maxQueueSize;
        private readonly int _maxCrashQueueSize;
        private readonly List<QueuedEvent> _events = new();
        private readonly List<QueuedCrash> _crashes = new();
        private bool _flushingEvents;
        private bool _flushingCrashes;
        private int _generation;

        public BackendTelemetrySink(
            IAllianceTransport http,
            Func<string?> token,
            Func<long>? utcNowSeconds = null,
            string appVersion = "",
            string platform = "",
            string locale = "",
            int maxBatchSize = 25,
            int maxQueueSize = 200,
            int maxCrashQueueSize = 20,
            string? sessionId = null)
        {
            _http = http ?? throw new ArgumentNullException(nameof(http));
            _token = token ?? throw new ArgumentNullException(nameof(token));
            _utcNowSeconds = utcNowSeconds ?? (() => DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            _appVersion = Truncate(appVersion, 32);
            _platform = Truncate(platform, 24);
            _locale = Truncate(locale, 24);
            _maxBatchSize = Math.Clamp(maxBatchSize, 1, 50);
            _maxQueueSize = Math.Max(_maxBatchSize, maxQueueSize);
            _maxCrashQueueSize = Math.Max(1, maxCrashQueueSize);
            SessionId = string.IsNullOrWhiteSpace(sessionId) ? Guid.NewGuid().ToString("N") : Truncate(sessionId, 64);
        }

        public string SessionId { get; }
        public int PendingEvents => _events.Count;
        public int PendingCrashes => _crashes.Count;

        public void Event(string name, IReadOnlyDictionary<string, string>? props)
        {
            if (FunnelEvents.Validate(name, props) != null)
            {
                return;
            }

            Dictionary<string, string>? copy = null;
            if (props != null && props.Count > 0)
            {
                copy = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var kv in props)
                {
                    if (kv.Value != null)
                    {
                        copy[kv.Key] = kv.Value;
                    }
                }
            }

            _events.Add(new QueuedEvent(name, copy, _utcNowSeconds()));
            while (_events.Count > _maxQueueSize)
            {
                _events.RemoveAt(0);
            }

            if (_events.Count >= _maxBatchSize)
            {
                FlushEvents();
            }
        }

        public void Crash(Exception error)
        {
            if (error == null)
            {
                return;
            }

            string type;
            string message;
            string stack;
            if (error is RedactedCrash rc)
            {
                type = Truncate(rc.OriginalType, 128);
                message = "";
                stack = "";
            }
            else
            {
                type = Truncate(error.GetType().FullName ?? error.GetType().Name, 128);
                message = Truncate(error.Message ?? "", 512);
                stack = Truncate(error.StackTrace ?? "", 4000);
            }

            if (string.IsNullOrEmpty(type))
            {
                type = "Exception";
            }

            _crashes.Add(new QueuedCrash(type, message, stack, _utcNowSeconds()));
            while (_crashes.Count > _maxCrashQueueSize)
            {
                _crashes.RemoveAt(0);
            }

            FlushCrashes();
        }

        public void Flush()
        {
            FlushEvents();
            FlushCrashes();
        }

        public void Clear()
        {
            _generation++;
            _events.Clear();
            _crashes.Clear();
        }

        private void FlushEvents()
        {
            if (_flushingEvents || _events.Count == 0)
            {
                return;
            }

            var token = _token();
            if (string.IsNullOrEmpty(token))
            {
                return;
            }

            var count = Math.Min(_maxBatchSize, _events.Count);
            var batch = _events.GetRange(0, count);
            var json = SerializeEvents(batch);
            var gen = _generation;
            _flushingEvents = true;
            _http.Send("POST", EventsPath, json, token, (status, _) =>
            {
                _flushingEvents = false;
                if (_generation != gen)
                {
                    return;
                }

                if (status >= 200 && status < 300)
                {
                    RemoveSent(_events, batch);
                    if (_events.Count > 0)
                    {
                        FlushEvents();
                    }

                    return;
                }

                if (status == 403)
                {
                    Clear();
                    return;
                }

                if (IsPermanentClientError(status))
                {
                    RemoveSent(_events, batch);
                    if (_events.Count > 0)
                    {
                        FlushEvents();
                    }
                }
            });
        }

        private void FlushCrashes()
        {
            if (_flushingCrashes || _crashes.Count == 0)
            {
                return;
            }

            var token = _token();
            if (string.IsNullOrEmpty(token))
            {
                return;
            }

            var count = Math.Min(10, _crashes.Count);
            var batch = _crashes.GetRange(0, count);
            var json = SerializeCrashes(batch);
            var gen = _generation;
            _flushingCrashes = true;
            _http.Send("POST", CrashesPath, json, token, (status, _) =>
            {
                _flushingCrashes = false;
                if (_generation != gen)
                {
                    return;
                }

                if (status >= 200 && status < 300)
                {
                    RemoveSent(_crashes, batch);
                    if (_crashes.Count > 0)
                    {
                        FlushCrashes();
                    }

                    return;
                }

                if (status == 403)
                {
                    Clear();
                    return;
                }

                if (IsPermanentClientError(status))
                {
                    RemoveSent(_crashes, batch);
                    if (_crashes.Count > 0)
                    {
                        FlushCrashes();
                    }
                }
            });
        }

        private string SerializeEvents(List<QueuedEvent> batch)
        {
            var w = new JsonWriter();
            w.Begin();
            w.Field("sessionId", SessionId);
            if (_appVersion.Length > 0)
            {
                w.Field("appVersion", _appVersion);
            }

            if (_platform.Length > 0)
            {
                w.Field("platform", _platform);
            }

            if (_locale.Length > 0)
            {
                w.Field("locale", _locale);
            }

            w.Key("events");
            w.BeginArray();
            for (var i = 0; i < batch.Count; i++)
            {
                var ev = batch[i];
                w.Begin();
                w.Field("name", ev.Name);
                w.Field("ts", (double)ev.Ts);
                if (ev.Props != null && ev.Props.Count > 0)
                {
                    w.Key("props");
                    w.Begin();
                    foreach (var kv in ev.Props)
                    {
                        w.Field(kv.Key, kv.Value);
                    }

                    w.End();
                }

                w.End();
            }

            w.EndArray();
            w.End();
            return w.ToString();
        }

        private string SerializeCrashes(List<QueuedCrash> batch)
        {
            var w = new JsonWriter();
            w.Begin();
            w.Field("sessionId", SessionId);
            if (_appVersion.Length > 0)
            {
                w.Field("appVersion", _appVersion);
            }

            if (_platform.Length > 0)
            {
                w.Field("platform", _platform);
            }

            w.Key("crashes");
            w.BeginArray();
            for (var i = 0; i < batch.Count; i++)
            {
                var c = batch[i];
                w.Begin();
                w.Field("type", c.Type);
                if (c.Message.Length > 0)
                {
                    w.Field("message", c.Message);
                }

                if (c.Stack.Length > 0)
                {
                    w.Field("stack", c.Stack);
                }

                w.Field("ts", (double)c.Ts);
                w.End();
            }

            w.EndArray();
            w.End();
            return w.ToString();
        }

        private static bool IsPermanentClientError(int status) =>
            status >= 400 && status < 500 && status != 401 && status != 408 && status != 409 && status != 429;

        private static void RemoveSent<T>(List<T> queue, List<T> sent) where T : class
        {
            for (var i = 0; i < sent.Count; i++)
            {
                queue.Remove(sent[i]);
            }
        }

        private static string Truncate(string? value, int max) =>
            string.IsNullOrEmpty(value) ? "" : value!.Length <= max ? value : value.Substring(0, max);
    }
}
