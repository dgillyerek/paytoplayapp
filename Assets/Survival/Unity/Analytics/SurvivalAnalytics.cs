#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Survival.Domain.Alliance;
using Survival.Domain.Analytics;
using Survival.Domain.Iap;
using Survival.Domain.Kids;
using Survival.Domain.Runner;
using Survival.Unity.Kids;
using UnityEngine;
using UnityEngine.Networking;

namespace Survival.Unity.Analytics
{
    /// <summary>
    /// App entry for funnel events + crashes. Always goes through <see cref="KidGatedAnalytics"/> /
    /// <see cref="KidGatedCrashReporter"/> (under-13 and unknown age are hard-off). Configured by
    /// <see cref="ChildSafetyConfig.Telemetry"/> (<c>first_party</c> → <see cref="BackendTelemetrySink"/>;
    /// <c>none</c> → <see cref="NoOpTelemetrySink"/>).
    /// </summary>
    public static class SurvivalAnalytics
    {
        private const string PrefsFirstOpenAt = "survival.analytics.first_open_at_unix";
        private const string PrefsReturnD1 = "survival.analytics.return_d1_sent";
        private const string PrefsReturnD7 = "survival.analytics.return_d7_sent";

        private static IAnalytics? _analytics;
        private static ICrashReporter? _crash;
        private static BackendTelemetrySink? _backendSink;
        private static SurvivalTelemetryHost? _host;
        private static bool _sessionStartSent;

        public static IAnalytics Analytics => _analytics ??= BuildAnalytics();
        public static ICrashReporter Crash => _crash ??= BuildCrash();

        public static void ResetForTests()
        {
            _analytics = null;
            _crash = null;
            _sessionStartSent = false;
        }

        /// <summary>
        /// Reads <c>telemetry.analytics_vendor</c> / <c>crash_vendor</c> from <see cref="KidSafety.Config"/> and attaches
        /// <see cref="BackendTelemetrySink"/> when <c>first_party</c> is selected.
        /// </summary>
        public static void Initialize()
        {
            var telemetry = KidSafety.Config.Telemetry;
            var useFirstParty =
                string.Equals(telemetry.AnalyticsVendor, BackendTelemetrySink.VendorId, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(telemetry.CrashVendor, BackendTelemetrySink.VendorId, StringComparison.OrdinalIgnoreCase);

            if (!useFirstParty)
            {
                _backendSink = null;
                KidSafety.SetVendorSink(NoOpTelemetrySink.Instance);
                return;
            }

            if (Application.isPlaying && _host == null)
            {
                var go = new GameObject("SurvivalTelemetryHost");
                UnityEngine.Object.DontDestroyOnLoad(go);
                _host = go.AddComponent<SurvivalTelemetryHost>();
            }

            _backendSink ??= new BackendTelemetrySink(
                new TelemetryTransport(),
                () => AllianceClient.SessionToken,
                appVersion: Application.version,
                platform: Application.platform.ToString().ToLowerInvariant(),
                locale: CultureInfo.CurrentCulture.Name);

            KidSafety.SetVendorSink(_backendSink);
        }

        public static void Flush() => _backendSink?.Flush();

        public static void ClearPending()
        {
            _backendSink?.Clear();
            _sessionStartSent = false;
            PlayerPrefs.DeleteKey(PrefsFirstOpenAt);
            PlayerPrefs.DeleteKey(PrefsReturnD1);
            PlayerPrefs.DeleteKey(PrefsReturnD7);
            PlayerPrefs.Save();
        }

        /// <summary>Records first_open / return_d1 / return_d7 once the player's age band is known.</summary>
        public static void RecordSessionStart()
        {
            if (_sessionStartSent || KidSafety.AgeBand == AgeBand.Unknown)
            {
                return;
            }

            _sessionStartSent = true;
            RecordOpen(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        }

        public static void RecordOpen(long nowUnix)
        {
            var stored = PlayerPrefs.GetString(PrefsFirstOpenAt, "");
            if (!long.TryParse(stored, NumberStyles.Integer, CultureInfo.InvariantCulture, out var firstOpen) || firstOpen <= 0)
            {
                PlayerPrefs.SetString(PrefsFirstOpenAt, nowUnix.ToString(CultureInfo.InvariantCulture));
                PlayerPrefs.Save();
                Analytics.Track(FunnelEvents.FirstOpen);
                return;
            }

            var days = (nowUnix - firstOpen) / 86400.0;
            var changed = false;
            if (days >= 1.0 && PlayerPrefs.GetInt(PrefsReturnD1, 0) == 0)
            {
                PlayerPrefs.SetInt(PrefsReturnD1, 1);
                changed = true;
                Analytics.Track(FunnelEvents.ReturnD1);
            }

            if (days >= 7.0 && PlayerPrefs.GetInt(PrefsReturnD7, 0) == 0)
            {
                PlayerPrefs.SetInt(PrefsReturnD7, 1);
                changed = true;
                Analytics.Track(FunnelEvents.ReturnD7);
            }

            if (changed)
            {
                PlayerPrefs.Save();
            }
        }

        public static void AgeGateShown() => Analytics.Track(FunnelEvents.AgeGateShown);

        public static void AgeGateCompleted(AgeBand band) =>
            Analytics.Track(FunnelEvents.AgeGateCompleted, FunnelEvents.BandOnly(AgeBands.Id(band)));

        public static void TutorialStepStart(string stepId) =>
            Analytics.Track(FunnelEvents.TutorialStepStart, FunnelEvents.Step(stepId));

        public static void TutorialStepComplete(string stepId) =>
            Analytics.Track(FunnelEvents.TutorialStepComplete, FunnelEvents.Step(stepId));

        public static void QuestStepComplete(string chainId, string questId, int stepIndex) =>
            Analytics.Track(FunnelEvents.QuestStepComplete, new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [FunnelEvents.PropChain] = chainId,
                [FunnelEvents.PropQuest] = questId,
                [FunnelEvents.PropStep] = stepIndex.ToString(CultureInfo.InvariantCulture),
            });

        public static void LevelUp(int level) => Analytics.Track(FunnelEvents.LevelUp, FunnelEvents.Level(level));

        public static void FirstBattle(string result) =>
            Analytics.Track(FunnelEvents.FirstBattle, new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [FunnelEvents.PropResult] = result,
            });

        public static void StoreView(string screen, string? source = null)
        {
            var props = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [FunnelEvents.PropScreen] = screen,
            };
            if (!string.IsNullOrEmpty(source))
            {
                props[FunnelEvents.PropSource] = source!;
            }

            Analytics.Track(FunnelEvents.StoreView, props);
        }

        public static void OfferShown(string offer, string surface, string? sku = null) =>
            Analytics.Track(FunnelEvents.OfferShown, FunnelEvents.Offer(offer, surface, sku));

        public static void OfferTapped(string offer, string surface, string? sku = null) =>
            Analytics.Track(FunnelEvents.OfferTapped, FunnelEvents.Offer(offer, surface, sku));

        public static void IapAttempt(string sku, string? offer = null, string? surface = null) =>
            Analytics.Track(FunnelEvents.IapAttempt, BuildIapProps(sku, null, offer, surface));

        public static void IapSuccess(string sku, string? offer = null, string? surface = null) =>
            Analytics.Track(FunnelEvents.IapSuccess, BuildIapProps(sku, null, offer, surface));

        public static void IapFail(string sku, string reason, string? offer = null, string? surface = null) =>
            Analytics.Track(FunnelEvents.IapFail, BuildIapProps(sku, reason, offer, surface));

        public static void RunnerResult(int level, bool won, RunnerPowerReport power) =>
            Analytics.Track(FunnelEvents.RunnerResult, FunnelEvents.RunnerOutcome(
                level,
                won,
                power.SquadPower,
                power.RequiredPower,
                power.Shortfall,
                power.ShortfallPct,
                power.Ratio));

        public static void GemShortfall(string surface, string action, int cost, int have) =>
            Analytics.Track(FunnelEvents.GemShortfall, FunnelEvents.Shortfall(surface, action, cost, have));

        private static Dictionary<string, string> BuildIapProps(string sku, string? reason, string? offer, string? surface)
        {
            var props = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [FunnelEvents.PropSku] = sku,
            };
            if (!string.IsNullOrEmpty(reason))
            {
                props[FunnelEvents.PropReason] = reason!;
            }

            if (!string.IsNullOrEmpty(offer))
            {
                props[FunnelEvents.PropOffer] = offer!;
            }

            if (!string.IsNullOrEmpty(surface))
            {
                props[FunnelEvents.PropSurface] = surface!;
            }

            return props;
        }

        private static IAnalytics BuildAnalytics()
        {
            // Vendor sink stays NoOp until Initialize/SetVendorSink; KidGated still hard-blocks under13/unknown.
            var bridge = new TelemetrySinkAnalytics(KidSafety.Telemetry);
            return new KidGatedAnalytics(bridge, () => KidSafety.AgeBand, () => KidSafety.Policy.Analytics);
        }

        private static ICrashReporter BuildCrash()
        {
            var bridge = new TelemetrySinkAnalytics(KidSafety.Telemetry);
            return new KidGatedCrashReporter(bridge, () => KidSafety.AgeBand, () => KidSafety.Policy.CrashReporting);
        }

        private sealed class TelemetryTransport : IAllianceTransport
        {
            public void Send(string method, string path, string? jsonBody, string? token, Action<int, string> done)
            {
                var api = AllianceClient.ApiUrl;
                if (string.IsNullOrEmpty(api) || _host == null || !Application.isPlaying)
                {
                    done(0, "");
                    return;
                }

                _host.StartCoroutine(SendCoroutine(api.TrimEnd('/') + path, method, jsonBody, token, done));
            }

            private static IEnumerator SendCoroutine(string url, string method, string? body, string? token, Action<int, string> done)
            {
                using var req = new UnityWebRequest(url, method)
                {
                    downloadHandler = new DownloadHandlerBuffer(),
                    timeout = 10,
                };
                if (body != null)
                {
                    req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
                    req.SetRequestHeader("Content-Type", "application/json");
                }

                if (!string.IsNullOrEmpty(token))
                {
                    req.SetRequestHeader("Authorization", "Bearer " + token);
                }

                yield return req.SendWebRequest();
                var status = req.result == UnityWebRequest.Result.ConnectionError ? 0 : (int)req.responseCode;
                done(status, req.downloadHandler?.text ?? "");
            }
        }

        private sealed class SurvivalTelemetryHost : MonoBehaviour
        {
            private float _flushTimer;
            private bool _handlingLog;

            private void OnEnable() => Application.logMessageReceived += OnLog;

            private void OnDisable() => Application.logMessageReceived -= OnLog;

            private void Update()
            {
                _flushTimer += Time.unscaledDeltaTime;
                if (_flushTimer >= 30f)
                {
                    _flushTimer = 0f;
                    SurvivalAnalytics.Flush();
                }
            }

            private void OnApplicationPause(bool paused)
            {
                if (paused)
                {
                    SurvivalAnalytics.Flush();
                }
            }

            private void OnApplicationQuit() => SurvivalAnalytics.Flush();

            private void OnLog(string condition, string stackTrace, LogType type)
            {
                if (_handlingLog || type != LogType.Exception)
                {
                    return;
                }

                _handlingLog = true;
                try
                {
                    var detail = string.IsNullOrEmpty(stackTrace) ? condition : condition + "\n" + stackTrace;
                    Crash.Report(new Exception(detail));
                }
                finally
                {
                    _handlingLog = false;
                }
            }
        }
    }
}
