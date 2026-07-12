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
using System.Collections.Generic;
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

            int centerX = BaseGame.ResolutionRect.Center.X;
            int portraitSize = BaseGame.XToRes(180);
            int maxTextWidth = BaseGame.XToRes(700);
            int lineSpacing = TextureFont.Height + BaseGame.YToRes(6);

            List<string> wrappedText = WrapText(line.Text, maxTextWidth);

            // Lay the whole block out from its total height so it's always
            // vertically centered and never runs past the bottom of the screen,
            // regardless of how many lines the text wraps to.
            int blockHeight = portraitSize + BaseGame.YToRes(20) + TextureFont.Height +
                BaseGame.YToRes(10) + wrappedText.Count * lineSpacing;
            int blockTop = BaseGame.ResolutionRect.Center.Y - blockHeight / 2;

            int portraitY = blockTop + (int)bobOffset;
            Rectangle portraitRect = new Rectangle(centerX - portraitSize / 2, portraitY, portraitSize, portraitSize);
            BaseGame.UI.Portrait.RenderOnScreen(portraitRect, line.PortraitRect, Color.White * alpha, false);

            int speakerY = blockTop + portraitSize + BaseGame.YToRes(20);
            TextureFont.WriteTextCentered(centerX, speakerY, line.Speaker, Color.Orange * alpha, 1.0f);

            int textY = speakerY + TextureFont.Height + BaseGame.YToRes(10);
            foreach (string textLine in wrappedText)
            {
                TextureFont.WriteTextCentered(centerX, textY, textLine, Color.White * alpha, 1.0f);
                textY += lineSpacing;
            }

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

        static List<string> WrapText(string text, int maxWidth)
        {
            List<string> lines = new List<string>();
            string current = "";

            foreach (string word in text.Split(' '))
            {
                string candidate = current.Length == 0 ? word : current + " " + word;
                if (current.Length > 0 && TextureFont.GetTextWidth(candidate) > maxWidth)
                {
                    lines.Add(current);
                    current = word;
                }
                else
                {
                    current = candidate;
                }
            }

            if (current.Length > 0)
                lines.Add(current);

            return lines;
        }
    }
}
