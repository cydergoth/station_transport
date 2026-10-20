using System.Collections.Generic;
using UnityEngine;

namespace StationTransport
{
    /// <summary>
    /// Speed and hold size for a fleet ship that isn't spawned. The game only computes these on
    /// a live <see cref="SpaceShip"/> (SpaceShip.CalculateShipStats), so this repeats the parts
    /// that matter: hull, engines, cargo bays, and for the hold the Supervisor crew, which can
    /// shrink it. Bonuses that only add (skills, equipment efficiency, difficulty) are left out, so
    /// the numbers are on the low side and a ship is never loaded past its real hold.
    /// </summary>
    internal static class ShipEstimates
    {
        private const int SpeedEffect = 4;
        private const int CargoSpaceEffect = 45;
        private const int ArmorEffect = 2;
        private const int HullBonusEffect = 28;
        private const float MinSpeed = 4f;

        public static float Speed(PlayerFleetMember member)
        {
            ShipModelData model = member.ModelData();
            if (model == null)
            {
                return MinSpeed;
            }
            float speed = EquipmentDB.GetEffect(Equipments(member), SpeedEffect) * model.speed / 10f;
            ShipClassDefinition[] classes = GameDefinitions.shipClassDef;
            int classIndex = (int)model.shipClass - 1;
            if (classes != null && classIndex >= 0 && classIndex < classes.Length)
            {
                speed = Mathf.Min(speed, classes[classIndex].maxVelocity);
            }
            return Mathf.Max(speed, MinSpeed);
        }

        /// <summary>
        /// The hold, as SpaceShip.CalculateShipStats sizes it: hull, cargo bays, then scaled by the
        /// Supervisor crew's efficiency (never below 0.75). An understaffed ship has a smaller hold.
        /// Equipment efficiency bonuses and difficulty bonuses only enlarge it, so leaving them out
        /// keeps the estimate on the safe side.
        /// </summary>
        public static int CargoSpace(PlayerFleetMember member)
        {
            ShipModelData model = member.ModelData();
            if (model == null)
            {
                return 0;
            }
            int hold = Mathf.RoundToInt(model.cargoSpace * (1f + EquipmentDB.GetEffect(Equipments(member), CargoSpaceEffect) / 100f));
            return Mathf.RoundToInt(hold * Mathf.Max(SupervisorEfficiency(member, model), MinCargoEfficiency));
        }

        private const float MinCargoEfficiency = 0.75f;

        /// <summary>ShipCrew.CalculateEfficiency for the Supervisor post, without equipment bonuses.</summary>
        private static float SupervisorEfficiency(PlayerFleetMember member, ShipModelData model)
        {
            const CrewPosition post = CrewPosition.Supervisor;
            int required = model.GetRequiredCrew(post);
            List<AssignedCrewMember> crew = member.shipData?.members ?? new List<AssignedCrewMember>();
            float total = 0f;
            int counted = 0;
            foreach (AssignedCrewMember assigned in crew)
            {
                CrewMember person = assigned.position == post ? CrewDB.GetCrewMember(assigned.crewMemberID) : null;
                if (person != null)
                {
                    total += person.GetSkillEfficiency(post, 1);
                    counted++;
                }
            }
            int divisor = required > counted ? required - counted : 0;
            // A co-pilot with the skill helps too.
            foreach (AssignedCrewMember assigned in crew)
            {
                CrewMember person = assigned.position == CrewPosition.Co_Pilot ? CrewDB.GetCrewMember(assigned.crewMemberID) : null;
                if (person != null && person.GetSkillRank(post) >= 0)
                {
                    total += person.GetSkillEfficiency(post, required);
                    counted++;
                }
            }
            divisor += counted;
            if (counted == 0)
            {
                return required == 0 ? 1f : 0.2f;
            }
            return total / divisor;
        }

        /// <summary>
        /// Full hull points: the hull's base, multiplied by installed armour if any, plus flat hull
        /// bonuses, as SpaceShip.CalculateShipStats works it out.
        /// </summary>
        public static float HullPoints(PlayerFleetMember member)
        {
            ShipModelData model = member.ModelData();
            if (model == null)
            {
                return 0f;
            }
            List<InstalledEquipment> equipments = Equipments(member);
            float armor = EquipmentDB.GetEffect(equipments, ArmorEffect);
            float hull = armor > 0f ? armor * model.hullPoints : model.hullPoints;
            return hull + EquipmentDB.GetEffect(equipments, HullBonusEffect);
        }

        /// <summary>Hold space taken, as CargoSystem.GetUsedCargoSpace counts it.</summary>
        public static float UsedCargoSpace(PlayerFleetMember member)
        {
            float used = 0f;
            List<CargoItem> cargo = member.shipData?.cargo;
            if (cargo == null)
            {
                return used;
            }
            foreach (CargoItem item in cargo)
            {
                if (item.stockStationID != -1)
                {
                    continue;
                }
                switch (item.itemType)
                {
                    case 1:
                        used += GameData.data.weaponList[item.itemID].space * item.qnt;
                        break;
                    case 2:
                        used += EquipmentDB.GetEquipment(item.itemID).space * item.qnt;
                        break;
                    case 3:
                        used += ItemDB.GetItem(item.itemID).weight * item.qnt;
                        break;
                    case 4:
                        used += ShipDB.GetModel(item.itemID).spaceOcupied * item.qnt;
                        break;
                }
            }
            return used;
        }

        private static List<InstalledEquipment> Equipments(PlayerFleetMember member)
        {
            return member.shipData?.equipments ?? new List<InstalledEquipment>();
        }
    }
}
