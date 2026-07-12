#region File Description
//-----------------------------------------------------------------------------
// AIController.cs
//
// Created By:
// Justin Raynard
//-----------------------------------------------------------------------------
#endregion

#region Using directives
using System.Collections.Generic;
using Microsoft.Xna.Framework;
#endregion

namespace HeavyGear.GameLogic
{
    /// <summary>
    /// First-pass computer opponent. Drives one unit decision per frame for an
    /// AI-controlled player, reusing the same movement/attack/LOS API GameScreen
    /// uses for human input. Pacing across frames falls out of the unit's own
    /// busy flags (InAnimation/IsShooting/IsAttacking/Projectiles) -- once a unit
    /// finishes acting it naturally becomes eligible again, or its turn ends.
    /// </summary>
    public static class AIController
    {
        public static void Update(Player aiPlayer)
        {
            if (HeavyGearManager.GameOver || HeavyGearManager.DeployMode)
                return;

            if (HeavyGearManager.ActivePlayer == null ||
                HeavyGearManager.ActivePlayer.PlayerIndex != aiPlayer.PlayerIndex)
                return;

            foreach (Unit unit in aiPlayer.Units)
            {
                if (!unit.IsAlive || !unit.IsTurn)
                    continue;

                if (unit.InAnimation || unit.IsShooting || unit.IsAttacking || unit.Projectiles.Count > 0)
                    continue;

                ActOnUnit(unit);
                break; // one decision per frame
            }
        }

        private static void ActOnUnit(Unit unit)
        {
            Unit target = FindNearestEnemy(unit);
            if (target == null)
            {
                unit.IsTurn = false;
                return;
            }

            // Only attempt to attack/reload if this activation's action hasn't
            // been spent yet -- mirrors the human action menu's gating on
            // !HasUsedActions. Without this, a stationary unit (HasMoved never
            // flips true for infantry that don't move) can attack and reload
            // forever, since Reload() has unlimited uses per battle.
            if (!unit.HasUsedActions && unit.Weapons.Count > 0)
            {
                int range = HeavyGearManager.Map.GetRange(unit.MapPosition, target.MapPosition);

                if (HeavyGearManager.Map.CheckLOS(unit, target))
                {
                    int usableWeaponIndex = FindUsableWeapon(unit, range);
                    if (usableWeaponIndex >= 0)
                    {
                        unit.Weapon = usableWeaponIndex;
                        unit.Attack(target);
                        return;
                    }

                    // Target is in range/LOS but no weapon can currently fire -- reload
                    // instead of wandering off, so the unit can attack next activation.
                    if (unit.Reload())
                        return;
                }
            }

            List<HexTile> moveArea = HeavyGearManager.Map.GetMoveArea(unit.MapPosition, unit.MP, unit.UnitType);
            HexTile bestTile = null;
            int bestRange = int.MaxValue;

            foreach (HexTile tile in moveArea)
            {
                int tileRange = HeavyGearManager.Map.GetRange(tile.MapPosition, target.MapPosition);
                if (tileRange < bestRange)
                {
                    bestRange = tileRange;
                    bestTile = tile;
                }
            }

            if (bestTile != null && bestTile.MapPosition != unit.MapPosition)
                unit.MoveUnit(HeavyGearManager.Map.GetMovePath(unit.MapPosition, bestTile.MapPosition));
            else
                unit.IsTurn = false;
        }

        /// <summary>
        /// Returns the index of a weapon on the unit that has ammo remaining and can
        /// reach the given range, preferring the currently selected weapon. Returns -1
        /// if no weapon can currently fire, so callers can fall back to moving/ending
        /// the turn instead of calling Attack() with a weapon that can't resolve
        /// (Vehicle.Attack() no-ops on empty ammo without consuming the unit's turn,
        /// which would otherwise leave the unit eligible for selection forever).
        /// </summary>
        private static int FindUsableWeapon(Unit unit, int range)
        {
            Weapon current = unit.Weapons[unit.Weapon];
            if (current.CurrentAmmo > 0 && range <= current.Range * 8)
                return unit.Weapon;

            for (int i = 0; i < unit.Weapons.Count; i++)
            {
                Weapon weapon = unit.Weapons[i];
                if (weapon.CurrentAmmo > 0 && range <= weapon.Range * 8)
                    return i;
            }

            return -1;
        }

        private static Unit FindNearestEnemy(Unit unit)
        {
            Unit nearest = null;
            int nearestRange = int.MaxValue;

            for (int i = 0; i < HeavyGearManager.NumberOfPlayers; i++)
            {
                Player player = HeavyGearManager.Player(i);
                if (player.PlayerIndex == unit.PlayerIndex)
                    continue;

                foreach (Unit enemy in player.Units)
                {
                    if (!enemy.IsAlive)
                        continue;

                    int range = HeavyGearManager.Map.GetRange(unit.MapPosition, enemy.MapPosition);
                    if (range < nearestRange)
                    {
                        nearestRange = range;
                        nearest = enemy;
                    }
                }
            }

            return nearest;
        }
    }
}
