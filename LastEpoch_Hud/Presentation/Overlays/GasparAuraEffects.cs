using System;
using Il2Cpp;
using LastEpoch_Hud.Scripts;
using LastEpoch_Hud.Scripts.Mods.Character.Gaspar;
using LastEpoch_Hud.Scripts.Mods.Items.Crafting;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LastEpoch_Hud.Presentation.Overlays;

/// <summary>
/// Gaspar's Core visuals on the character. Trinity: faint particles of the current element (rising embers, falling frost,
/// jumping sparks). Divergence: a fire, a frost and a lightning line running out from under the feet. Convergence: a faint
/// elemental bubble, gone while the Barrier is empty.
/// </summary>
internal static class GasparAuraEffects
{
    private const int MoteCount = 18;
    private const float LineLength = 1.1f, BubbleWidth = 2.4f, BubbleHeight = 1.05f, TowardCamera = .55f;
    private const float AnimationStep = 1f / 30f;
    private static readonly Color[] Tints = { new(1f, .45f, .12f), new(.35f, .7f, 1f), new(.65f, .42f, 1f) };
    private static readonly SpriteRenderer[] motes = new SpriteRenderer[MoteCount];
    private static readonly SpriteRenderer[] lines = new SpriteRenderer[3];
    private static readonly SpriteRenderer[] shells = new SpriteRenderer[2];
    private static SpriteRenderer glow;
    private static Sprite[] moteArt, lineArt;
    private static Sprite glowSprite;
    private static GameObject root;
    private static Actor owner;
    private static Material material, additive;
    private static Camera camera;
    private static float nextAnimation, lastAmount, struck;
    private static bool unavailable;

    internal static void Tick()
    {
        var actor = Refs_Manager.player_actor;
        var player = Refs_Manager.player_data;
        if (!Scenes.IsGameScene() || player.IsNullOrDestroyed() || !player.IsOffline
            || actor.IsNullOrDestroyed() || actor.health.IsNullOrDestroyed() || actor.health.currentHealth <= 0)
        {
            Clear();
            return;
        }
        int element = -1;
        for (int i = 0; i < 3; i++)
            if (GasparBuffs.IsActive(actor, (GasparBuffKind)i)) element = i;
        bool divergence = GasparBuffs.IsActive(actor, GasparBuffKind.Divergence);
        bool convergence = GasparBuffs.IsActive(actor, GasparBuffKind.Convergence);
        if (element < 0 && !divergence && !convergence) { Clear(); return; }
        if (unavailable) return;
        if (owner != actor) Clear();
        if (root == null)
        {
            try { Create(actor); }
            catch (Exception ex)
            {
                Clear();
                unavailable = true;
                Main.logger_instance?.Warning("Gaspar aura: " + ex.Message);
                return;
            }
        }
        root.transform.position = actor.transform.position;
        float now = Time.time;
        if (now < nextAnimation) return;
        nextAnimation = now + AnimationStep;
        if (camera.IsNullOrDestroyed()) camera = Camera.main;
        float barrier = 0f;
        if (convergence && GasparCombat.BarrierMaximum > 0)
            barrier = Mathf.Clamp01(GasparCombat.Barrier.Amount / GasparCombat.BarrierMaximum);
        Animate(element, divergence, barrier, now, camera);
    }

    private static void Create(Actor actor)
    {
        moteArt = OrbArt.Sheet("gaspar_motes", 3, 1);
        lineArt = OrbArt.Sheet("gaspar_lines", 1, 3);
        var bubbleArt = OrbArt.Named("gaspar_bubble");
        if (bubbleArt == null || Array.Exists(moteArt, f => f == null) || Array.Exists(lineArt, f => f == null))
            throw new InvalidOperationException("Generated Gaspar textures are missing.");
        owner = actor;
        root = new GameObject("Gaspar_Aura") { hideFlags = HideFlags.HideAndDontSave };
        root.transform.position = actor.IsNullOrDestroyed() ? Vector3.zero : actor.transform.position;
        material = GasparSprites.Material(false);
        additive = GasparSprites.Material(true);
        glowSprite = GasparSprites.Glow();
        glow = GasparSprites.Create("Trinity_Glow", root.transform, glowSprite, material, 0);
        GasparSprites.SetWidth(glow, 1.9f);
        glow.transform.localPosition = Vector3.up * .95f;
        for (int i = 0; i < motes.Length; i++)
            motes[i] = GasparSprites.Create("Trinity_Mote_" + i, root.transform, moteArt[0], material, 2);
        for (int i = 0; i < lines.Length; i++)
            lines[i] = GasparSprites.Create("Divergence_Line_" + i, root.transform, lineArt[i], material, 1);
        for (int i = 0; i < shells.Length; i++)
            shells[i] = GasparSprites.Create("Convergence_Shell_" + i, root.transform, bubbleArt, i == 0 ? material : additive, 3 + i);
        camera = Camera.main;
        nextAnimation = 0f;
        lastAmount = struck = 0f;
    }

    private static float Hash(int n) => Mathf.Repeat(Mathf.Sin(n * 12.9898f) * 43758.5453f, 1f);

    private static void Animate(int element, bool divergence, float barrier, float time, Camera camera)
    {
        Quaternion facing = camera != null ? camera.transform.rotation : Quaternion.identity;
        AnimateTrinity(element, time, facing);

        for (int i = 0; i < lines.Length; i++)
        {
            lines[i].enabled = divergence;
            if (!divergence) continue;
            float yaw = i * 120f + time * 9f;
            float pulse = .5f + .5f * Mathf.Sin(time * 2.6f + i * 2.1f);
            float length = LineLength * (.92f + .12f * pulse);
            var direction = Quaternion.Euler(0, yaw, 0) * Vector3.right;
            GasparSprites.SetWidth(lines[i], length);
            // Lying flat, running from just beside the feet outwards.
            lines[i].transform.localRotation = Quaternion.Euler(90, yaw, 0);
            lines[i].transform.localPosition = direction * (.12f + length * .5f) + Vector3.up * .05f;
            lines[i].color = new Color(1f, 1f, 1f, .72f + .28f * pulse);
        }

        // A hit on the Barrier lights the bubble up for a moment.
        float amount = GasparCombat.Barrier.Amount;
        if (amount < lastAmount - 1f) struck = 1f;
        lastAmount = amount;
        struck = Mathf.Max(0f, struck - AnimationStep * 3f);
        for (int i = 0; i < shells.Length; i++)
        {
            shells[i].enabled = barrier > 0f;
            if (barrier <= 0f) continue;
            var toward = camera != null ? -camera.transform.forward * TowardCamera : Vector3.zero;
            shells[i].transform.position = root.transform.position + Vector3.up * BubbleHeight + toward;
            shells[i].transform.rotation = facing * Quaternion.Euler(0, 0, i == 0 ? time * 11f : -time * 17f + 140f);
            GasparSprites.SetWidth(shells[i], BubbleWidth * (1f + .015f * Mathf.Sin(time * 2f + i)) * (i == 0 ? 1f : .97f));
            float alpha = (i == 0 ? .38f : .08f) + (i == 0 ? .3f : .1f) * barrier + struck * .3f;
            shells[i].color = new Color(1f, 1f, 1f, alpha);
        }
    }

    private static void AnimateTrinity(int element, float time, Quaternion facing)
    {
        bool shown = element >= 0;
        glow.enabled = shown;
        if (shown)
        {
            var tint = Tints[element];
            glow.transform.rotation = facing;
            glow.color = new Color(tint.r, tint.g, tint.b, .13f + .05f * Mathf.Sin(time * 3f));
        }
        for (int i = 0; i < motes.Length; i++)
        {
            var mote = motes[i];
            mote.enabled = shown;
            if (!shown) continue;
            mote.sprite = moteArt[element];
            float speed = element == 0 ? .65f : element == 1 ? .32f : 2.6f;
            float cycle = time * speed * (.75f + .5f * Hash(i * 7 + 1)) + Hash(i * 13 + 2);
            int n = Mathf.FloorToInt(cycle);
            float life = cycle - n;
            int seed = n * 31 + i * 101;
            float angle = Hash(seed) * Mathf.PI * 2f + (element == 2 ? 0f : life * 1.2f);
            float radius = .24f + .36f * Hash(seed + 1);
            // Embers rise, frost falls, sparks flash in place.
            float height = element == 0 ? .1f + life * 1.8f
                : element == 1 ? 1.95f - life * 1.75f
                : .2f + 1.5f * Hash(seed + 2);
            mote.transform.localPosition = new Vector3(Mathf.Cos(angle) * radius, height, Mathf.Sin(angle) * radius);
            float spin = element == 0 ? Mathf.Sin(life * 9f + i) * 14f : element == 1 ? life * 160f + i * 40f : Hash(seed + 3) * 360f;
            mote.transform.rotation = facing * Quaternion.Euler(0, 0, spin);
            float size = (element == 0 ? .3f : element == 1 ? .22f : .34f) * (.7f + .6f * Hash(seed + 4));
            if (element == 0) size *= 1f - life * .5f;
            GasparSprites.SetWidth(mote, size);
            mote.color = new Color(1f, 1f, 1f, Mathf.Sin(life * Mathf.PI) * .75f);
        }
    }

    internal static void Clear()
    {
        if (root != null) Object.Destroy(root);
        if (material != null) Object.Destroy(material);
        if (additive != null) Object.Destroy(additive);
        if (glowSprite != null)
        {
            Object.Destroy(glowSprite.texture);
            Object.Destroy(glowSprite);
        }
        for (int i = 0; i < motes.Length; i++) motes[i] = null;
        for (int i = 0; i < lines.Length; i++) lines[i] = null;
        for (int i = 0; i < shells.Length; i++) shells[i] = null;
        glow = null;
        glowSprite = null;
        material = additive = null;
        root = null;
        owner = null;
        camera = null;
        unavailable = false;
        // OrbArt owns the cached generated textures.
    }
}
