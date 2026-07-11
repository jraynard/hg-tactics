#region File Description
//-----------------------------------------------------------------------------
// GameResultStats.cs
//
// Created By:
// Justin Raynard
//-----------------------------------------------------------------------------
#endregion

namespace HeavyGear.GameLogic
{
    /// <summary>
    /// Snapshot of a finished battle's outcome and stats for the local human
    /// player. Must be captured while HeavyGearManager.Player(0)/PlayerWon are
    /// still populated -- HeavyGearManager.ReturnToMenu() nulls them out.
    /// </summary>
    public class GameResultStats
    {
        public bool Won;
        public int DamageDealt;
        public int DamageTaken;
        public int UnitsLost;
        public int ShotsFired;
        public int ShotsHit;

        public static GameResultStats Capture()
        {
            Player localPlayer = HeavyGearManager.Player(0);

            return new GameResultStats
            {
                Won = HeavyGearManager.PlayerWon == 0,
                DamageDealt = localPlayer.DamageDealt,
                DamageTaken = localPlayer.DamageTaken,
                UnitsLost = localPlayer.UnitsLost,
                ShotsFired = localPlayer.ShotsFired,
                ShotsHit = localPlayer.ShotsHit,
            };
        }
    }
}
