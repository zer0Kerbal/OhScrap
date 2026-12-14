using System;
using System.Collections.Generic;
using KSP.Localization;
using UnityEngine;

namespace OhScrap
{
    /// <summary>
    /// Public events for part failures and repairs, so other mods can react without reading the log.
    /// Channel A: part.SendEvent on the part itself (modules of the same part, like TweakScale does).
    /// Channel B: named EventData, found with GameEvents.FindEvent&lt;EventData&lt;BaseEventDetails&gt;&gt;("OnOhScrapPartFailed")
    /// (no reference to OhScrap.dll needed).
    /// Payload (BaseEventDetails keys): InstanceID, issuer, vesselId, failureKey, failureType, cause.
    /// cause = roll | forced | repair. failureKey is the stable localization key; failureType is the displayed text.
    /// </summary>
    internal static class OhScrapEvents
    {
        public const string FailedName = "OnOhScrapPartFailed";
        public const string RepairedName = "OnOhScrapPartRepaired";
        public const string UnknownKey = "#OHS-failure-unknown";

        private static EventData<BaseEventDetails> onPartFailed;
        private static EventData<BaseEventDetails> onPartRepaired;

        // Creates the named events. Called at game start (OhScrapEventsLoader), so that receivers can find them
        // with GameEvents.FindEvent from the main menu on, before any part has failed.
        internal static void Init()
        {
            if (onPartFailed == null) onPartFailed = new EventData<BaseEventDetails>(FailedName);
            if (onPartRepaired == null) onPartRepaired = new EventData<BaseEventDetails>(RepairedName);
        }

        // Module type -> localization key of its failure text (the "-02" keys in the localization files).
        private static readonly Dictionary<string, string> keys = new Dictionary<string, string>
        {
            { "AntennaFailureModule", "#OHS-ant-02" }, { "RTAntennaFailureModule", "#OHS-ant-02" },
            { "ControlSurfaceFailureModule", "#OHS-csurf-02" }, { "FARControlSurfaceFailureModule", "#OHS-csurf-02" },
            { "BatteryFailureModule", "#OHS-bat-02" }, { "AlternatorFailureModule", "#OHS-alt-02" },
            { "TankFailureModule", "#OHS-tank-02" }, { "LightFailureModule", "#OHS-lit-02" },
            { "ReactionWheelFailureModule", "#OHS-rw-02" },
            { "ParachuteFailureModule", "#OHS-chut-02" }, { "FARParachuteFailureModule", "#OHS-chut-02" },
            { "SRBFailureModule", "#OHS-srb-02" }, { "LandingGearFailureModule", "#OHS-gear-02" },
            { "DecouplerFailureModule", "#OHS-dcp-02" }, { "RCSFailureModule", "#OHS-rcs-02" },
        };

        internal static string KeyFor(BaseFailureModule m)
        {
            string type = m.GetType().Name;
            if (type == "SolarPanelFailureModule")
                return m.failureType == Localizer.Format("#OHS-sol-03") ? "#OHS-sol-03" : "#OHS-sol-02";
            string key;
            return keys.TryGetValue(type, out key) ? key : UnknownKey; // engine and coolant core have fixed texts
        }

        /// <summary>Call once, on the transition to failed (not on the per-frame upkeep of a failure).</summary>
        public static void NotifyFailed(BaseFailureModule m, string cause)
        {
            if (m == null || m.failureNotified || !m.FailureApplied()) return;
            if (Send(m, FailedName, cause)) m.failureNotified = true;
        }

        /// <summary>Call once per repaired module, after RepairPart().</summary>
        public static void NotifyRepaired(BaseFailureModule m, string cause)
        {
            // Only a failure whose event was sent in this session gets a repair event (a failure loaded from a save
            // has none), and an SRB is never really repaired (SRBFailureModule.RepairPart only shows a message).
            if (m == null || !m.failureNotified) return;
            m.failureNotified = false;
            if (m.isSRB) return;
            Send(m, RepairedName, cause);
        }

        private static bool Send(BaseFailureModule m, string name, string cause)
        {
            try
            {
                Init();
                EventData<BaseEventDetails> evt = name == FailedName ? onPartFailed : onPartRepaired;
                if (m == null || m.part == null) return false;
                if (KRASHWrapper.simulationActive()) return false; // a simulated failure is not part of the career
                BaseEventDetails d = new BaseEventDetails(BaseEventDetails.Sender.USER);
                d.Set<int>("InstanceID", m.part.GetInstanceID());
                d.Set<Type>("issuer", m.GetType());
                d.Set<Guid>("vesselId", m.vessel != null ? m.vessel.id : Guid.Empty);
                d.Set<string>("failureKey", KeyFor(m));
                d.Set<string>("failureType", m.failureType);
                d.Set<string>("cause", cause);
                m.part.SendEvent(name, d, 0);
                evt.Fire(d);
                return true;
            }
            catch (Exception e)
            {
                // a broken receiver must never break the failure itself
                Debug.Log("[OhScrap]: " + name + " receiver error: " + e);
                return true;
            }
        }
    }

    [KSPAddon(KSPAddon.Startup.Instantly, true)]
    internal class OhScrapEventsLoader : MonoBehaviour
    {
        void Awake()
        {
            OhScrapEvents.Init();
            Destroy(this);
        }
    }
}
