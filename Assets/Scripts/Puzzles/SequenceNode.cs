using UnityEngine;

namespace LostKingdom
{
    /// <summary>A rune-carved stone (touched with E) or floor tile (stepped on) that is part of a <see cref="SequencePuzzle"/>.</summary>
    public sealed class SequenceNode : InteractionTarget
    {
        public Glyph glyph;
        public SequencePuzzle puzzle;
        public Renderer runeRenderer;
        public Light runeLight;
        public bool activatedByStepping;
        public Color litColor = new Color(.45f, .95f, 1f);

        public bool Lit { get; private set; }
        public override string Prompt => "Touch the " + Glyphs.Name(glyph) + " rune";
        public override bool Available => !activatedByStepping && !Lit && puzzle && !puzzle.Solved;

        void Awake() => SetLit(false, true);

        public override void Interact(PlayerMovement actor) { if (Available) puzzle.Press(this); }

        void OnTriggerEnter(Collider other)
        {
            if (!activatedByStepping || Lit || !puzzle || puzzle.Solved) return;
            if (other.GetComponentInParent<PlayerMovement>() && GameManager.Instance && GameManager.Instance.IsPlaying) puzzle.Press(this);
        }

        public void SetLit(bool lit, bool silent = false)
        {
            Lit = lit;
            Vfx.SetGlow(runeRenderer ? (Component)runeRenderer : this, lit ? litColor * 3f : litColor * .12f);
            if (runeLight) runeLight.enabled = lit;
            if (lit && !silent) Vfx.Burst(transform.position + Vector3.up * 1.2f, litColor, 18, 1.4f, .1f);
        }
    }
}
