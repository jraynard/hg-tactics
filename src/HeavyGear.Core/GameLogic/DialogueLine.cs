#region File Description
//-----------------------------------------------------------------------------
// DialogueLine.cs
//
// Created By:
// Justin Raynard
//-----------------------------------------------------------------------------
#endregion

#region Using directives
using Microsoft.Xna.Framework;
#endregion

namespace HeavyGear.GameLogic
{
    /// <summary>
    /// A single line of cutscene dialogue: who's speaking, what they say,
    /// and which portrait art (from UIRenderer's Portrait*GfxRect atlas
    /// regions) to show for them.
    /// </summary>
    public struct DialogueLine
    {
        public string Speaker;
        public string Text;
        public Rectangle PortraitRect;
        public bool PortraitOnRight;

        public DialogueLine(string speaker, string text, Rectangle portraitRect, bool portraitOnRight = false)
        {
            Speaker = speaker;
            Text = text;
            PortraitRect = portraitRect;
            PortraitOnRight = portraitOnRight;
        }
    }
}
