#region File Description
//-----------------------------------------------------------------------------
// ResultScreen.cs
//
// Created By:
// Justin Raynard
//-----------------------------------------------------------------------------
#endregion

#region Using directives
using HeavyGear.Graphics;
using HeavyGear.GameLogic;
using Microsoft.Xna.Framework;
#endregion

namespace HeavyGear.GameScreens
{
    /// <summary>
    /// Shows mission success/failure and battle stats after a battle ends.
    /// Owns returning to the main menu -- GameScreen defers teardown to this
    /// screen so HeavyGearManager.ReturnToMenu() doesn't null out player/map
    /// state before the stats have been captured and displayed.
    /// </summary>
    class ResultScreen : IGameScreen
    {
        readonly GameResultStats stats;

        public ResultScreen(GameResultStats stats)
        {
            this.stats = stats;
        }

        public bool Render()
        {
            BaseGame.UI.MenuUI.RenderOnScreen(BaseGame.ResolutionRect, UIRenderer.MenuBackgroundGfxRect);

            int centerX = BaseGame.ResolutionRect.Center.X;
            int y = BaseGame.YToRes(220);

            string headline = stats.Won ? "MISSION SUCCESS" : "MISSION FAILED";
            Color headlineColor = stats.Won ? Color.LightGreen : Color.OrangeRed;
            TextureFont.WriteTextCentered(centerX, y, headline, headlineColor, 1.0f);

            y += BaseGame.YToRes(60);
            TextureFont.WriteTextCentered(centerX, y, "Damage Dealt: " + stats.DamageDealt);
            y += BaseGame.YToRes(30);
            TextureFont.WriteTextCentered(centerX, y, "Damage Taken: " + stats.DamageTaken);
            y += BaseGame.YToRes(30);
            TextureFont.WriteTextCentered(centerX, y, "Units Lost: " + stats.UnitsLost);
            y += BaseGame.YToRes(30);
            TextureFont.WriteTextCentered(centerX, y, "Shots Fired/Hit: " + stats.ShotsFired + "/" + stats.ShotsHit);

            y += BaseGame.YToRes(60);
            TextureFont.WriteTextCentered(centerX, y, "Click or press Start to continue");

            if (Input.GamePadStartPressed || Input.GamePadAJustPressed || Input.GamePadBackJustPressed || Input.GamePadBJustPressed ||
                Input.MouseLeftButtonJustPressed || Input.MouseRightButtonJustPressed ||
                Input.KeyboardSpaceJustPressed || Input.KeyboardEscapeJustPressed)
            {
                // ReturnToMenu() clears the stack and pushes a fresh MainMenu;
                // returning true here would instead pop that fresh MainMenu
                // (AddGameScreen/Clear+Push always act on the current stack
                // top, not "this" screen specifically).
                HeavyGearManager.ReturnToMenu();
                return false;
            }

            return false;
        }
    }
}
