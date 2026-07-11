#region File Description
//-----------------------------------------------------------------------------
// EncounterSetup.cs
//
// Created By:
// Justin Raynard
//-----------------------------------------------------------------------------
#endregion

#region Using directives
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using HeavyGear.GameLogic;
#endregion

namespace HeavyGear.GameScreens
{
    /// <summary>
    /// Builds and launches the scripted "Boss Gear Skirmish" single-player
    /// encounter, bypassing LocalScreen's army-builder wizard entirely --
    /// squads, map, and unit placement are all hardcoded here.
    /// </summary>
    public static class EncounterSetup
    {
        public static void StartBossGearSkirmish()
        {
            HeavyGearManager.StartLocal(2);

            HeavyGearManager.Player(0).Squads = new List<Squad>
            {
                new Squad(new List<Unit> { Units.Hunter(0, 0, Experience.Qualified, true) })
            };

            HeavyGearManager.Player(1).Squads = new List<Squad>
            {
                Squads.NorthInfantry(1, 0),
                new Squad(new List<Unit> { Units.Grizzly(1, 1, Experience.Veteran, true) })
            };
            HeavyGearManager.Player(1).IsAIControlled = true;

            HeavyGearManager.Map = new Map("BossGearSkirmish.xml");

            // Pre-place every unit directly -- this skips GameScreen's deploy-menu
            // UI entirely, since DeployEndTurn() only checks that positions are
            // already valid before flipping DeployMode off.
            HeavyGearManager.Player(0).Units[0].MapPosition = new Point(1, 1);

            List<Unit> enemyUnits = HeavyGearManager.Player(1).Units;
            enemyUnits[0].MapPosition = new Point(7, 9);
            enemyUnits[1].MapPosition = new Point(8, 9);
            enemyUnits[2].MapPosition = new Point(9, 9);
            enemyUnits[3].MapPosition = new Point(8, 10);

            HeavyGearManager.DeployEndTurn();
            HeavyGearManager.AddGameScreen(new GameScreen());
        }
    }
}
