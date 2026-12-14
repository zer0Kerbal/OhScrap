using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using KSP.Localization;

namespace OhScrap
{
    /*Failures for parachutes when Ferram Aerospace is installed. FAR uses it's own implementation of realchute. 
     * If chute is stowed, it will arm. If you are in an atmosphere it will deploy. If you are not in an atmosphere, it will
     * deploy as soon as you enter one. You cannot disarm the chute without repairing the part. You cannot repack the chute without repairing the part. 
     */

    class FARParachuteFailureModule : BaseFailureModule
    {
        PartModule chute;

        public override bool FailureAllowed()
        {
            return HighLogic.CurrentGame.Parameters.CustomParams<Settings>().ParachuteFailureModuleAllowed;
        }

        protected override void Overrides()
        {
            Fields["displayChance"].guiName = Localizer.Format("#OHS-chut-00");
            Fields["safetyRating"].guiName = Localizer.Format("#OHS-chut-01");
            failureType = Localizer.Format("#OHS-chut-02");

            foreach (PartModule pm in part.Modules)
            {
                if (pm.moduleName.Equals("RealChuteFAR"))
                {
                    chute = pm;
                }
            }
        }


        internal override bool FailureApplied() { return chute != null && chute.vessel == FlightGlobals.ActiveVessel; }

        public override void FailPart()
        {

            if (chute == null) return;
            if (OhScrap.highlight) OhScrap.SetFailedHighlight();
            if (chute.vessel != FlightGlobals.ActiveVessel) return;
            if (hasFailed) return;
            if (ModWrapper.FerramWrapper.IsDeployed(chute))
            {
                ModWrapper.FerramWrapper.CutChute(chute);
                chute.Events["GUIRepack"].active = false;
            }
            else
            {
                ModWrapper.FerramWrapper.DeployChute(chute); //Will deploy the chute right away, ignoring chutes min altitude/pressure. 
                chute.Events["GUIDisarm"].active = false;
                chute.Events["GUIRepack"].active = false;


            }
            hasFailed = true;
            //PlaySound();
        }

        public override void RepairPart() //turn off highlight and repack with one of realchutes spares.
        {
            chute.Events["GUIDisarm"].active = true;
            chute.Events["GUIRepack"].active = true;
        }
    }
}