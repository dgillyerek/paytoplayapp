#nullable enable
using System;
using System.Collections.Generic;
using Survival.Domain.Analytics;
using Survival.Domain.Iap;
using Survival.Domain.Kids;
using Xunit;

namespace Survival.Domain.Tests
{
    public class AnalyticsTests
    {
        [Fact]
        public void Funnel_schema_accepts_core_events_and_rejects_pii_props()
        {
            Assert.Null(FunnelEvents.Validate(FunnelEvents.FirstOpen, null));
            Assert.Null(FunnelEvents.Validate(FunnelEvents.AgeGateCompleted, FunnelEvents.BandOnly("under13")));
            Assert.Equal("bad_band", FunnelEvents.Validate(FunnelEvents.AgeGateCompleted, FunnelEvents.BandOnly("2013-01-01")));
            Assert.Equal("band_required", FunnelEvents.Validate(FunnelEvents.AgeGateCompleted, new Dictionary<string, string>()));
            Assert.StartsWith("forbidden_prop:", FunnelEvents.Validate(FunnelEvents.LevelUp, new Dictionary<string, string>
            {
                ["level"] = "3",
                ["device_id"] = "abc",
            })!);
            Assert.Equal("unknown_event", FunnelEvents.Validate("behavioral_profile", null));
            Assert.Equal("unexpected_prop:sku", FunnelEvents.Validate(FunnelEvents.LevelUp, FunnelEvents.Sku("gems")));
        }

        [Fact]
        public void All_funnel_names_are_registered()
        {
            var expected = new[]
            {
                FunnelEvents.FirstOpen, FunnelEvents.AgeGateShown, FunnelEvents.AgeGateCompleted,
                FunnelEvents.TutorialStepStart, FunnelEvents.TutorialStepComplete, FunnelEvents.QuestStepComplete,
                FunnelEvents.LevelUp, FunnelEvents.FirstBattle, FunnelEvents.StoreView,
                FunnelEvents.IapAttempt, FunnelEvents.IapSuccess, FunnelEvents.IapFail,
                FunnelEvents.ReturnD1, FunnelEvents.ReturnD7,
                FunnelEvents.OfferShown, FunnelEvents.OfferTapped, FunnelEvents.RunnerResult, FunnelEvents.GemShortfall,
            };
            foreach (var name in expected)
            {
                Assert.True(FunnelEvents.IsKnown(name), name);
            }

            Assert.Equal(expected.Length, FunnelEvents.AllNames.Count);
        }

        [Fact]
        public void New_funnel_events_accept_valid_payloads_and_reject_bad_ones()
        {
            Assert.Null(FunnelEvents.Validate(FunnelEvents.OfferShown, FunnelEvents.Offer("offer.gems_m", "gem_shop", "sku.hard_m")));
            Assert.Null(FunnelEvents.Validate(FunnelEvents.OfferTapped, FunnelEvents.Offer("offer.power_t1", "power_packs")));
            Assert.Equal("offer_required", FunnelEvents.Validate(FunnelEvents.OfferShown, new Dictionary<string, string> { ["surface"] = "gem_shop" }));
            Assert.Equal("surface_required", FunnelEvents.Validate(FunnelEvents.OfferTapped, new Dictionary<string, string> { ["offer"] = "x" }));

            Assert.Null(FunnelEvents.Validate(FunnelEvents.RunnerResult, FunnelEvents.RunnerOutcome(7, false, 0.5, 1.0, 0.5, 50, 0.5)));
            Assert.Equal("bad_result", FunnelEvents.Validate(FunnelEvents.RunnerResult, new Dictionary<string, string>
            {
                ["level"] = "1", ["result"] = "draw", ["squad_power"] = "1", ["required_power"] = "1",
                ["power_shortfall"] = "0", ["power_shortfall_pct"] = "0", ["power_ratio"] = "1",
            }));

            Assert.Null(FunnelEvents.Validate(FunnelEvents.GemShortfall, FunnelEvents.Shortfall("wishing_well", "well_toss", 40, 10)));
            Assert.Equal("action_required", FunnelEvents.Validate(FunnelEvents.GemShortfall, new Dictionary<string, string> { ["surface"] = "orb" }));

            Assert.Null(FunnelEvents.Validate(FunnelEvents.StoreView, new Dictionary<string, string> { ["screen"] = "gem_shop", ["source"] = "shortfall" }));
            Assert.Null(FunnelEvents.Validate(FunnelEvents.IapAttempt, new Dictionary<string, string> { ["sku"] = "sku.hard_m", ["offer"] = "offer.gems_m", ["surface"] = "gem_shop" }));
            Assert.StartsWith("forbidden_prop:", FunnelEvents.Validate(FunnelEvents.OfferShown, new Dictionary<string, string>
            {
                ["offer"] = "x", ["surface"] = "y", ["email"] = "a@b.c",
            })!);
        }

        [Theory]
        [InlineData(AgeBand.Under13)]
        [InlineData(AgeBand.Unknown)]
        public void Kid_gate_drops_everything_for_under13_and_unknown(AgeBand band)
        {
            var rec = new RecordingAnalytics();
            var analytics = new KidGatedAnalytics(rec, () => band, () => TelemetryMode.Full);
            var crash = new KidGatedCrashReporter(rec, () => band, () => TelemetryMode.Full);

            Assert.False(analytics.Enabled);
            analytics.Track(FunnelEvents.FirstOpen);
            crash.Report(new InvalidOperationException("boom"));
            Assert.Empty(rec.Events);
            Assert.Empty(rec.Crashes);
        }

        [Fact]
        public void Kid_gate_forwards_safe_events_for_thirteen_plus()
        {
            var rec = new RecordingAnalytics();
            var analytics = new KidGatedAnalytics(rec, () => AgeBand.ThirteenPlus, () => TelemetryMode.Full);
            Assert.True(analytics.Enabled);

            analytics.Track(FunnelEvents.AgeGateCompleted, FunnelEvents.BandOnly("13plus"));
            analytics.Track(FunnelEvents.LevelUp, new Dictionary<string, string> { ["level"] = "5", ["ad_id"] = "nope" });
            Assert.Single(rec.Events);
            Assert.Equal(FunnelEvents.AgeGateCompleted, rec.Events[0].Name);
            Assert.Equal("13plus", rec.Events[0].Props![FunnelEvents.PropBand]);
        }

        [Fact]
        public void Kid_gate_respects_off_mode_even_for_adults()
        {
            var rec = new RecordingAnalytics();
            var analytics = new KidGatedAnalytics(rec, () => AgeBand.ThirteenPlus, () => TelemetryMode.Off);
            analytics.Track(FunnelEvents.FirstOpen);
            Assert.Empty(rec.Events);
        }

        [Fact]
        public void Limited_mode_strips_non_limited_props_for_adults()
        {
            var rec = new RecordingAnalytics();
            var analytics = new KidGatedAnalytics(rec, () => AgeBand.ThirteenPlus, () => TelemetryMode.Limited);
            analytics.Track(FunnelEvents.QuestStepComplete, new Dictionary<string, string>
            {
                [FunnelEvents.PropChain] = "quest.chain.starter",
                [FunnelEvents.PropQuest] = "q1",
                [FunnelEvents.PropStep] = "2",
            });
            Assert.Single(rec.Events);
            Assert.True(rec.Events[0].Props!.ContainsKey(FunnelEvents.PropStep));
            Assert.False(rec.Events[0].Props!.ContainsKey(FunnelEvents.PropChain));
            Assert.False(rec.Events[0].Props!.ContainsKey(FunnelEvents.PropQuest));
        }

        [Fact]
        public void Crash_limited_redacts_to_type_name()
        {
            var rec = new RecordingAnalytics();
            var crash = new KidGatedCrashReporter(rec, () => AgeBand.ThirteenPlus, () => TelemetryMode.Limited);
            crash.Report(new InvalidOperationException("secret path /Users/kid"));
            Assert.Single(rec.Crashes);
            Assert.IsType<RedactedCrash>(rec.Crashes[0]);
            Assert.DoesNotContain("secret", rec.Crashes[0].Message);
        }

        [Fact]
        public void NoOp_sinks_are_safe_defaults()
        {
            NoOpAnalytics.Instance.Track(FunnelEvents.FirstOpen);
            NoOpCrashReporter.Instance.Report(new Exception("x"));
        }

        private sealed class ScriptedTransport : Survival.Domain.Alliance.IAllianceTransport
        {
            public readonly List<(string Method, string Path, string? Body, string? Token)> Calls = new();
            public readonly Queue<int> Statuses = new();

            public void Send(string method, string path, string? jsonBody, string? token, Action<int, string> done)
            {
                Calls.Add((method, path, jsonBody, token));
                done(Statuses.Count > 0 ? Statuses.Dequeue() : 200, "{}");
            }
        }

        [Fact]
        public void Backend_sink_queues_while_unsigned_in_and_flushes_on_batch_or_explicit_flush()
        {
            var http = new ScriptedTransport();
            string? token = null;
            var sink = new BackendTelemetrySink(http, () => token, () => 1_700_000_000L, maxBatchSize: 3, maxQueueSize: 10);

            sink.Event(FunnelEvents.FirstOpen, null);
            sink.Event(FunnelEvents.StoreView, new Dictionary<string, string> { ["screen"] = "gem_shop" });
            Assert.Equal(2, sink.PendingEvents);
            Assert.Empty(http.Calls);

            token = "tok";
            sink.Flush();
            Assert.Equal(0, sink.PendingEvents);
            Assert.Single(http.Calls);
            Assert.Equal("POST", http.Calls[0].Method);
            Assert.Equal(BackendTelemetrySink.EventsPath, http.Calls[0].Path);
            Assert.Contains("\"first_open\"", http.Calls[0].Body);

            http.Calls.Clear();
            sink.Event(FunnelEvents.ReturnD1, null);
            sink.Event(FunnelEvents.ReturnD7, null);
            sink.Event(FunnelEvents.LevelUp, FunnelEvents.Level(2));
            Assert.Single(http.Calls);
            Assert.Equal(0, sink.PendingEvents);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(401)]
        [InlineData(409)]
        [InlineData(429)]
        [InlineData(500)]
        public void Backend_sink_retries_transient_failures(int status)
        {
            var http = new ScriptedTransport();
            http.Statuses.Enqueue(status);
            var sink = new BackendTelemetrySink(http, () => "tok", maxBatchSize: 1);
            sink.Event(FunnelEvents.FirstOpen, null);
            Assert.Equal(1, sink.PendingEvents);

            http.Statuses.Enqueue(200);
            sink.Flush();
            Assert.Equal(0, sink.PendingEvents);
        }

        [Fact]
        public void Backend_sink_drops_permanent_400_clears_on_403_and_evicts_when_full()
        {
            var http = new ScriptedTransport();
            http.Statuses.Enqueue(400);
            var sink = new BackendTelemetrySink(http, () => "tok", maxBatchSize: 1, maxQueueSize: 2);
            sink.Event(FunnelEvents.FirstOpen, null);
            Assert.Equal(0, sink.PendingEvents);

            http.Statuses.Clear();
            http.Statuses.Enqueue(403);
            sink.Event(FunnelEvents.ReturnD1, null);
            sink.Event(FunnelEvents.ReturnD7, null);
            Assert.Equal(0, sink.PendingEvents);
            Assert.Equal(0, sink.PendingCrashes);

            http.Calls.Clear();
            http.Statuses.Clear();
            var capped = new BackendTelemetrySink(http, () => null, maxBatchSize: 2, maxQueueSize: 2);
            capped.Event(FunnelEvents.FirstOpen, null);
            capped.Event(FunnelEvents.ReturnD1, null);
            capped.Event(FunnelEvents.ReturnD7, null);
            Assert.Equal(2, capped.PendingEvents);
        }

        [Fact]
        public void Backend_sink_crash_flush_redacts_and_clear_drops_queues()
        {
            var http = new ScriptedTransport();
            var sink = new BackendTelemetrySink(http, () => "tok", maxCrashQueueSize: 5);
            sink.Crash(new RedactedCrash("System.NullReferenceException"));
            Assert.Equal(0, sink.PendingCrashes);
            Assert.Single(http.Calls);
            Assert.Equal(BackendTelemetrySink.CrashesPath, http.Calls[0].Path);
            Assert.Contains("NullReferenceException", http.Calls[0].Body);
            Assert.DoesNotContain("secret", http.Calls[0].Body);

            http.Calls.Clear();
            http.Statuses.Clear();
            var offline = new BackendTelemetrySink(http, () => null);
            offline.Event(FunnelEvents.FirstOpen, null);
            offline.Crash(new InvalidOperationException("secret path"));
            Assert.Equal(1, offline.PendingEvents);
            Assert.Equal(1, offline.PendingCrashes);
            offline.Clear();
            Assert.Equal(0, offline.PendingEvents);
            Assert.Equal(0, offline.PendingCrashes);
        }
    }
}
