using Jotunn.Entities;

namespace RavenCouriers.Items
{
    // Optional cheat/test access. Normal play uses the inventory recipe on BookItem.
    internal sealed class RcBookCommand : ConsoleCommand
    {
        public override string Name => "rc_book";
        public override string Help => "Give yourself a blank RC_Book. Optional arguments become its initial title.";
        public override bool IsCheat => true;

        public override void Run(string[] args)
        {
            Player player = Player.m_localPlayer;
            if (player == null)
            {
                Plugin.Error("rc_book: no local player.");
                return;
            }

            string title = args != null && args.Length > 0 ? string.Join(" ", args) : null;
            bool added = BookItem.GiveTo(player, title);
            Plugin.Info($"rc_book: accepted={added}; title={title ?? BookDocument.DefaultTitle}.");
        }

        public override void Run(string[] args, Terminal terminal)
        {
            Run(args);
        }
    }
}
