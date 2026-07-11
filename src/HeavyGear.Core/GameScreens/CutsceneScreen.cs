#region File Description
//-----------------------------------------------------------------------------
// CutsceneScreen.cs
//
// Created By:
// Justin Raynard
//-----------------------------------------------------------------------------
#endregion

#region Using directives
using System;
using HeavyGear.Graphics;
using HeavyGear.GameLogic;
using Microsoft.Xna.Framework;
#endregion

namespace HeavyGear.GameScreens
{
    /// <summary>
    /// Plays a short line-by-line dialogue cutscene over a static background,
    /// then hands off to the callback that starts the encounter. Modeled on
    /// the minimal CreditsScreen pattern -- one full-screen background blit
    /// plus hand-drawn text, no generic dialog widget.
    /// </summary>
    class CutsceneScreen : IGameScreen
    {
        const float FadeInDurationMs = 300.0f;
        const float BobPeriodMs = 1400.0f;
        const float BobAmplitudePixels = 6.0f;

        readonly DialogueLine[] lines;
        readonly Action onComplete;

        int currentLine;
        float lineTimeMs;
        bool completed;

        public CutsceneScreen(DialogueLine[] lines, Action onComplete)
        {
            this.lines = lines;
            this.onComplete = onComplete;
        }

        public bool Render()
        {
            // Placeholder full-screen background until dedicated cutscene art exists.
            BaseGame.UI.TitleScreen.RenderOnScreen(BaseGame.ResolutionRect);

            DialogueLine line = lines[currentLine];
            lineTimeMs += HeavyGearManager.ElapsedTimeThisFrameInMilliseconds;

            float alpha = Math.Min(lineTimeMs / FadeInDurationMs, 1.0f);
            float bobOffset = (float)Math.Sin(lineTimeMs / BobPeriodMs * MathHelper.TwoPi) * BobAmplitudePixels;

            int portraitSize = BaseGame.XToRes(200);
            int portraitX = line.PortraitOnRight
                ? BaseGame.ResolutionRect.Right - portraitSize - BaseGame.XToRes(60)
                : BaseGame.ResolutionRect.X + BaseGame.XToRes(60);
            int portraitY = BaseGame.YToRes(380) + (int)bobOffset;

            Rectangle portraitRect = new Rectangle(portraitX, portraitY, portraitSize, portraitSize);
            BaseGame.UI.Portrait.RenderOnScreen(portraitRect, line.PortraitRect, Color.White * alpha, false);

            int textX = BaseGame.ResolutionRect.X + BaseGame.XToRes(80);
            int textY = BaseGame.YToRes(600);
            TextureFont.WriteText(textX, textY, line.Speaker, Color.Orange * alpha);
            TextureFont.WriteText(textX, textY + BaseGame.YToRes(24), line.Text, Color.White * alpha);

            if (Input.KeyboardEscapeJustPressed)
            {
                // Push the encounter screen and stay put underneath it -- this
                // screen's own Render() won't run again while GameScreen is on
                // top. Returning true here would instead pop the screen that
                // onComplete() just pushed (AddGameScreen always pops the
                // current stack top, not "this" screen specifically).
                Finish();
                return false;
            }

            if (!completed &&
                (Input.GamePadAJustPressed || Input.GamePadStartPressed ||
                 Input.MouseLeftButtonJustPressed || Input.MouseRightButtonJustPressed ||
                 Input.KeyboardSpaceJustPressed))
            {
                currentLine++;
                lineTimeMs = 0;

                if (currentLine >= lines.Length)
                    Finish();
            }

            return false;
        }

        void Finish()
        {
            if (completed)
                return;

            completed = true;
            onComplete();
        }
    }
}
