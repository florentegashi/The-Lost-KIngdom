using UnityEngine;

namespace LostKingdom
{
    /// <summary>
    /// A worn inscription that, once read, points the way onward: it shows its verse on the clue card, sets a
    /// progress flag (which can reveal an area on the parchment map), updates the objective and wakes its targets.
    /// </summary>
    public sealed class Inscription : InteractionTarget
    {
        public string inscriptionId = "verse";
        public Glyph glyph = Glyph.Moon;
        [TextArea] public string verse;
        [TextArea] public string objective;
        public Renderer carving;
        [Tooltip("Woken when the inscription is first read, and again on load if it was read before.")]
        public MonoBehaviour[] targets;

        public override string Prompt => "Read the inscription";
        public override bool Gesture => false;
        string Flag => (Levels.Current != null ? Levels.Current.Scene : "Scene") + "/" + inscriptionId;
        public bool Read => GameProgress.HasFlag(Flag);

        System.Collections.IEnumerator Start()
        {
            Vfx.SetGlow(carving ? (Component)carving : this, Read ? new Color(.9f, .7f, .35f) * .6f : new Color(.5f, .9f, 1f) * .9f);
            yield return null; // let targets initialise first
            if (Read) Wake();
        }

        void Wake() { foreach (var t in targets) if (t is IActivatable a) a.Activate(); }

        public override void Interact(PlayerMovement actor)
        {
            var game = GameManager.Instance;
            bool first = !Read;
            GameProgress.SetFlag(Flag);
            AudioDirector.Instance.PlayAt(Sfx.Shimmer, transform.position, .8f);
            Vfx.SetGlow(carving ? (Component)carving : this, new Color(.9f, .7f, .35f) * .6f);
            if (!game) return;
            game.ui.ShowClue(glyph, 0, verse, first);
            if (first) { Wake(); if (!string.IsNullOrEmpty(objective)) game.SetObjective(objective); }
        }
    }
}
