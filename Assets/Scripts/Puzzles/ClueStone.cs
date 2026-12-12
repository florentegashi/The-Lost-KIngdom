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

        public override string Prompt => "Examine the carving";
        public override bool Gesture => false;
        string Flag => (Levels.Current != null ? Levels.Current.Scene : "Scene") + "/clue/" + clueId;
        public bool Read => GameProgress.HasFlag(Flag);

        void Start() => Vfx.SetGlow(carving ? (Component)carving : this, Read ? new Color(.9f, .7f, .35f) * .6f : new Color(.5f, .9f, 1f) * .9f);

        public override void Interact(PlayerMovement actor)
        {
            var game = GameManager.Instance;
            bool first = !Read;
            GameProgress.SetFlag(Flag);
            AudioDirector.Instance.PlayAt(Sfx.Shimmer, transform.position, .8f);
            Vfx.SetGlow(carving ? (Component)carving : this, new Color(.9f, .7f, .35f) * .6f);
            if (game) game.ui.ShowClue(glyph, order, verse, first);
        }
    }
}
