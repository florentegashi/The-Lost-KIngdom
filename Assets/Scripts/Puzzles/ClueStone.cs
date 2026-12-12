using UnityEngine;

namespace LostKingdom
{
    /// <summary>
    /// A weathered carving that reveals one part of a rune sequence: a glyph and a number of notches (its place in
    /// the order). Read clues are kept on the parchment map.
    /// </summary>
    public sealed class ClueStone : InteractionTarget
    {
        public string clueId = "clue";
        public Glyph glyph;
        [Range(1, 6)] public int order = 1;
        [TextArea] public string verse;
        public Renderer carving;
        [Tooltip("Objective while carvings remain unread. {0} = read, {1} = total.")]
        public string pendingObjective = "Find the old carvings that tell how to wake the standing stones ({0}/{1})";
        public string completeObjective = "Wake the Circle of Stones in the order the carvings tell";

        public override string Prompt => "Examine the carving";
        public override bool Gesture => false;
        string Flag => (Levels.Current != null ? Levels.Current.Scene : "Scene") + "/clue/" + clueId;
        public bool Read => GameProgress.HasFlag(Flag);

        void Start() => Vfx.SetGlow(carving ? (Component)carving : this, Read ? new Color(.9f, .7f, .35f) * .6f : new Color(.5f, .9f, 1f) * .9f);

        /// <summary>Objective text reflecting how many carvings of this level have been read.</summary>
        public static string ProgressObjective()
        {
            var all = FindObjectsByType<ClueStone>(FindObjectsSortMode.None);
            int read = 0; foreach (var c in all) if (c.Read) read++;
            if (all.Length == 0) return "";
            var first = all[0];
            return read < all.Length ? string.Format(first.pendingObjective, read, all.Length) : first.completeObjective;
        }

        public override void Interact(PlayerMovement actor)
        {
            var game = GameManager.Instance;
            bool first = !Read;
            GameProgress.SetFlag(Flag);
            AudioDirector.Instance.PlayAt(Sfx.Shimmer, transform.position, .8f);
            Vfx.SetGlow(carving ? (Component)carving : this, new Color(.9f, .7f, .35f) * .6f);
            if (game) { game.ui.ShowClue(glyph, order, verse, first); if (first) game.SetObjective(ProgressObjective()); }
        }
    }
}
