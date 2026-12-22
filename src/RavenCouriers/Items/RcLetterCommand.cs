using System;
using Jotunn.Entities;

namespace RavenCouriers.Items
{
    // Optional cheat/test access. Normal play uses the inventory recipe on LetterItem.
    internal sealed class RcLetterCommand : ConsoleCommand
    {
        public override string Name => "rc_letter";
        public override string Help => "Give yourself a blank RC_Letter. Optional arguments become its initial text.";
        public override bool IsCheat => true;

        public override void Run(string[] args)
        {
            Player player = Player.m_localPlayer;
            if (player == null)
            {
                Plugin.Error("rc_letter: no local player.");
                return;
            }

            string text = args != null && args.Length > 0 ? string.Join(" ", args) : "";
            bool added = LetterItem.GiveTo(player, text);
            Plugin.Info($"rc_letter: accepted={added}; textLength={text.Length}.");
        }

        public override void Run(string[] args, Terminal terminal)
        {
            Run(args);
        }
    }
}