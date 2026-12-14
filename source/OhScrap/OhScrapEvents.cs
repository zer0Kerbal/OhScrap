using System;
using System.Collections.Generic;
using KSP.Localization;
using UnityEngine;

namespace OhScrap
{
    /// <summary>
    /// Public events for part failures and repairs, so other mods can react without reading the log.
    /// Channel A: part.SendEvent on the part itself (modules of the same part, like TweakScale does).
    /// Channel B: named EventData, found by name with GameEvents.FindEvent (an EventData of BaseEventDetails), e.g. "OnOhScrapPartFailed"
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
            // TODO: the solar panel has two failures (#OHS-sol-02 retraction, #OHS-sol-03 sun tracking) and the module only
            // keeps the localized text in failureType, so the key is guessed by comparing it with the text of -03. It falls
            // back to -02 if failureType is "none" or another mod changed the text. Better: a field in the module that
            // records which failure was applied. Not done here to keep this change out of the existing modules.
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

        /// <summary>Call once per repaired module that had failed, after RepairPart(). Also sent for a failure that was
        /// loaded from a save (no failed event was sent in this session): receivers should ignore an InstanceID they never saw.
        /// Not sent for SRBs: SRBFailureModule.RepairPart only shows a message, the booster is not repaired.</summary>
        public static void NotifyRepaired(BaseFailureModule m, string cause)
        {
            if (m == null) return;
            m.failureNotified = false;
            if (m.isSRB) return;
            Send(m, RepairedName, cause);
        }

        // true if at least one channel dispatched the event
        private static bool Send(BaseFailureModule m, string name, string cause)
        {
            BaseEventDetails d;
            EventData<BaseEventDetails> evt;
            try
            {
                Init();
                evt = name == FailedName ? onPartFailed : onPartRepaired;
                if (m == null || m.part == null) return false;
                if (KRASHWrapper.simulationActive()) return false; // a simulated failure is not part of the career
                d = new BaseEventDetails(BaseEventDetails.Sender.USER);
                d.Set<int>("InstanceID", m.part.GetInstanceID());
                d.Set<Type>("issuer", m.GetType());
                d.Set<Guid>("vesselId", m.vessel != null ? m.vessel.id : Guid.Empty);
                d.Set<string>("failureKey", KeyFor(m));
                d.Set<string>("failureType", m.failureType);
                d.Set<string>("cause", cause);
            }
            catch (Exception e)
            {
                Debug.Log("[OhScrap]: " + name + " could not be built: " + e);
                return false;
            }
            bool sent = false;
            // each channel on its own: a broken receiver on one must not hide the event from the other, nor break the failure itself
            try { m.part.SendEvent(name, d, 0); sent = true; }
            catch (Exception e) { Debug.Log("[OhScrap]: " + name + " part receiver error: " + e); }
            try { evt.Fire(d); sent = true; }
            catch (Exception e) { Debug.Log("[OhScrap]: " + name + " receiver error: " + e); }
            return sent;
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
