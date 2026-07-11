#region File Description
//-----------------------------------------------------------------------------
// Dialogue.cs
//
// Created By:
// Justin Raynard
//-----------------------------------------------------------------------------
#endregion

#region Using directives
using HeavyGear.Graphics;
#endregion

namespace HeavyGear.GameLogic
{
    /// <summary>
    /// Hand-authored dialogue scripts for cutscenes. Placeholder banter until
    /// real writing/art is ready -- reuses existing unit portraits as stand-ins
    /// for the speaking characters.
    /// </summary>
    public static class Dialogue
    {
        public static readonly DialogueLine[] SkirmishIntro = new DialogueLine[]
        {
            new DialogueLine("Command", "We've got a raiding party inside the perimeter. Rifles and one Gear, moving in from the ridge.", UIRenderer.PortraitInfantryGfxRect, false),
            new DialogueLine("Pilot", "Copy that. Powering up now, I'll hold the line.", UIRenderer.PortraitHunterGfxRect, true),
            new DialogueLine("Command", "Watch that Gear -- it's the one that hit the depot last week. Don't underestimate it.", UIRenderer.PortraitInfantryGfxRect, false),
            new DialogueLine("Pilot", "Understood. Moving out.", UIRenderer.PortraitHunterGfxRect, true),
        };
    }
}
