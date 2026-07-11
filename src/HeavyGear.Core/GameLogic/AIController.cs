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

            if (unit.Weapons.Count > 0)
            {
                Weapon weapon = unit.Weapons[unit.Weapon];
                int range = HeavyGearManager.Map.GetRange(unit.MapPosition, target.MapPosition);

                if (range <= weapon.Range * 8 && HeavyGearManager.Map.CheckLOS(unit, target))
                {
                    unit.Attack(target);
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
