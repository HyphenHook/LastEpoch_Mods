using System;
using Il2Cpp;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using LastEpoch_Hud.Scripts;
using LastEpoch_Hud.Scripts.Mods.Character.Lagon;
using LastEpoch_Hud.Scripts.Mods.Items.Crafting;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace LastEpoch_Hud.Presentation.Overlays;

/// <summary>
/// Lagon's Core visuals. Tempest: stacked wind swirls whirl around the character. Conduit: a blue charge glow with
/// flickering electric arcs. Grounding: a small crackling lightning field under the feet.
/// </summary>
internal static class LagonAuraEffects
{
    private const int WhirlLayers = 3;
    private const int ArcCount = 7;
    // Small charges that cling to the body, not big bolts around it (metres tall, metres from the centre line).
    private const float ArcMinHeight = .15f, ArcHeightRange = .17f;
    private const float ArcMinRadius = .1f, ArcRadiusRange = .22f;
    // The effect animates at this rate. It is slow enough to save the interop calls, fast enough to look continuous.
    private const float AnimationStep = 1f / 30f;
    private static readonly GameObject[] groups = new GameObject[3];
    private static readonly SpriteRenderer[] whirl = new SpriteRenderer[WhirlLayers];
    private static readonly SpriteRenderer[] arcs = new SpriteRenderer[ArcCount];
    private static readonly int[] arcCycle = new int[ArcCount];
    private static readonly bool[] arcShown = new bool[ArcCount];
    private static float[] arcUnitScale;
    private static float nextAnimation;
    private static Camera camera;
    private static SpriteRenderer chargeGlow;
    private static SpriteRenderer fieldA;
    private static SpriteRenderer fieldB;
    private static Sprite[] arcArt;
    private static Texture2D glowTexture;
    private static Sprite glowSprite;
    private static GameObject root;
    private static Actor owner;
    private static Material spriteMaterial;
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
        int mask = 0;
        for (int i = 0; i < groups.Length; i++)
            if (LagonBuffs.IsActive(actor, (LagonBuffKind)i)) mask |= 1 << i;
        if (mask == 0) { Clear(); return; }
        if (unavailable) return;
        if (owner != actor) Clear();
        if (root == null)
        {
            try { Create(actor); }
            catch (Exception ex)
            {
                Clear();
                unavailable = true;
                Main.logger_instance?.Warning("Lagon aura: " + ex.Message);
                return;
            }
        }
        root.transform.position = actor.transform.position;
        float now = Time.time;
        if (now < nextAnimation) return;
        nextAnimation = now + AnimationStep;
        if (camera.IsNullOrDestroyed()) camera = Camera.main;
        Animate(mask, now, camera);
    }

    private static Shader FindShader(params string[] names)
    {
        foreach (string name in names)
        {
            var shader = Shader.Find(name);
            if (shader != null && shader.isSupported) return shader;
        }
        throw new InvalidOperationException("No supported lightning sprite shader is loaded.");
    }

    private static void Create(Actor actor)
    {
        var swirlArt = OrbArt.Named("lagon_wind_swirl");
        var fieldArt = OrbArt.Named("lagon_ground_field");
        arcArt = OrbArt.Sheet("lagon_arcs", 2, 2);
        if (swirlArt == null || fieldArt == null || arcArt.Length != 4 || Array.Exists(arcArt, frame => frame == null))
            throw new InvalidOperationException("Generated Lagon lightning textures are missing.");
        owner = actor;
        root = new GameObject("Lagon_Aura") { hideFlags = HideFlags.HideAndDontSave };
        root.transform.position = actor.IsNullOrDestroyed() ? Vector3.zero : actor.transform.position;
        spriteMaterial = new Material(FindShader("Sprites/Default")) { hideFlags = HideFlags.HideAndDontSave };
        for (int i = 0; i < groups.Length; i++)
        {
            groups[i] = new GameObject("Lagon_" + (LagonBuffKind)i);
            groups[i].transform.SetParent(root.transform, false);
        }
        for (int i = 0; i < whirl.Length; i++)
        {
            whirl[i] = SpriteObject("Tempest_WindSwirl_" + i, 0, swirlArt);
            SetWidth(whirl[i], .7f + i * .12f);
            whirl[i].transform.localPosition = new Vector3(0, .2f + i * .55f, 0);
        }
        glowTexture = CreateGlowTexture();
        glowSprite = Sprite.Create(glowTexture, new Rect(0, 0, glowTexture.width, glowTexture.height), new Vector2(.5f, .5f), 64f);
        glowSprite.hideFlags = HideFlags.HideAndDontSave;
        chargeGlow = SpriteObject("Conduit_ChargeGlow", 1, glowSprite);
        SetHeight(chargeGlow, 2.1f);
        chargeGlow.transform.localPosition = Vector3.up * .95f;
        arcUnitScale = new float[arcArt.Length];
        for (int i = 0; i < arcArt.Length; i++) arcUnitScale[i] = 1f / arcArt[i].bounds.size.y;
        for (int i = 0; i < arcs.Length; i++)
        {
            arcs[i] = SpriteObject("Conduit_Arc_" + i, 1, arcArt[i % arcArt.Length]);
            arcs[i].sortingOrder = 1;
            arcCycle[i] = int.MinValue;
            arcShown[i] = false;
        }
        fieldA = SpriteObject("Grounding_LightningField", 2, fieldArt);
        fieldB = SpriteObject("Grounding_LightningFieldCrossfade", 2, fieldArt);
        foreach (var field in new[] { fieldA, fieldB })
        {
            SetWidth(field, 2f);
            field.transform.localPosition = Vector3.up * .045f;
            field.transform.localRotation = Quaternion.Euler(90, 0, 0);
        }
        fieldB.sortingOrder = fieldA.sortingOrder + 1;
        nextAnimation = 0f;
        camera = Camera.main;
        Animate(7, 0, camera);
    }

    private static float Hash(int n) => Mathf.Repeat(Mathf.Sin(n * 12.9898f) * 43758.5453f, 1f);

    private static void Animate(int mask, float time, Camera camera)
    {
        for (int i = 0; i < groups.Length; i++)
        {
            bool active = (mask & (1 << i)) != 0;
            if (groups[i].activeSelf != active) groups[i].SetActive(active);
        }
        Quaternion facing = camera != null ? camera.transform.rotation : Quaternion.identity;
        if ((mask & 1) != 0)
        {
            for (int i = 0; i < whirl.Length; i++)
            {
                float spin = time * (95f + i * 28f) * (i % 2 == 0 ? 1f : -1f);
                whirl[i].transform.localRotation = Quaternion.Euler(90, 0, spin);
                var position = whirl[i].transform.localPosition;
                position.y = .2f + i * .55f + Mathf.Sin(time * 1.3f + i * 1.7f) * .05f;
                whirl[i].transform.localPosition = position;
                // Faint, thin gusts like a gale aura rather than a solid swirl.
                whirl[i].color = new Color(.85f, .97f, 1f, .2f + .07f * Mathf.Sin(time * 1.9f + i));
            }
        }
        if ((mask & 2) != 0)
        {
            chargeGlow.transform.rotation = facing;
            chargeGlow.color = new Color(.45f, .75f, 1f, .2f + .09f * Mathf.Sin(time * 7f) + .05f * Hash(Mathf.FloorToInt(time * 14f)));
            for (int i = 0; i < arcs.Length; i++)
            {
                // Each arc lives for a short random time, then jumps to a new place on the body and shape.
                float cycle = time / (.26f + .22f * Hash(i * 3 + 1)) + i * .37f;
                int n = Mathf.FloorToInt(cycle);
                float phase = cycle - n;
                int seed = n * 17 + i * 101;
                if (n != arcCycle[i])
                {
                    // Pose, sprite and size only change when the arc jumps, not on every update.
                    arcCycle[i] = n;
                    arcShown[i] = Hash(seed) > .3f;
                    arcs[i].enabled = arcShown[i];
                    if (arcShown[i])
                    {
                        float angle = Hash(seed + 1) * Mathf.PI * 2f;
                        float radius = ArcMinRadius + ArcRadiusRange * Hash(seed + 2);
                        arcs[i].transform.localPosition = new Vector3(Mathf.Cos(angle) * radius,
                            .2f + 1.3f * Hash(seed + 3), Mathf.Sin(angle) * radius);
                        arcs[i].transform.rotation = facing * Quaternion.Euler(0, 0, Hash(seed + 4) * 360f);
                        int frame = Mathf.FloorToInt(Hash(seed + 5) * arcArt.Length) % arcArt.Length;
                        arcs[i].sprite = arcArt[frame];
                        float scale = (ArcMinHeight + ArcHeightRange * Hash(seed + 6)) * arcUnitScale[frame];
                        arcs[i].transform.localScale = new Vector3(scale, scale, scale);
                    }
                }
                if (arcShown[i])
                    arcs[i].color = new Color(.85f, .95f, 1f, Mathf.Sin(phase * Mathf.PI) * .95f);
            }
        }
        if ((mask & 4) != 0)
        {
            float flicker = .7f + .3f * Hash(Mathf.FloorToInt(time * 12f));
            fieldA.transform.localRotation = Quaternion.Euler(90, 0, time * 18f);
            fieldB.transform.localRotation = Quaternion.Euler(90, 0, -time * 29f + 70f);
            SetWidth(fieldB, 2.3f + .12f * Mathf.Sin(time * 3.1f));
            fieldA.color = new Color(.8f, .93f, 1f, (.55f + .15f * Mathf.Sin(time * 2.4f)) * flicker);
            fieldB.color = new Color(.6f, .82f, 1f, (.38f + .12f * Mathf.Sin(time * 3.7f + 1f)) * (1.7f - flicker));
        }
    }

    private static SpriteRenderer SpriteObject(string name, int group, Sprite sprite)
    {
        var go = new GameObject(name);
        go.transform.SetParent(groups[group].transform, false);
        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sharedMaterial = spriteMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return renderer;
    }

    private static void SetHeight(SpriteRenderer renderer, float height)
    {
        float scale = height / renderer.sprite.bounds.size.y;
        renderer.transform.localScale = new Vector3(scale, scale, scale);
    }

    private static void SetWidth(SpriteRenderer renderer, float width)
    {
        float scale = width / renderer.sprite.bounds.size.x;
        renderer.transform.localScale = new Vector3(scale, scale, scale);
    }

    private static Texture2D CreateGlowTexture()
    {
        var texture = new Texture2D(64, 64, TextureFormat.RGBA32, false)
        {
            name = "Conduit_ChargeGlow", hideFlags = HideFlags.HideAndDontSave,
            wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
        };
        var pixels = new Color[64 * 64];
        for (int y = 0; y < 64; y++)
        for (int x = 0; x < 64; x++)
        {
            float dx = (x + .5f) / 32f - 1;
            float dy = (y + .5f) / 32f - 1;
            float falloff = Mathf.Clamp01(1 - Mathf.Sqrt(dx * dx + dy * dy));
            pixels[y * 64 + x] = new Color(.7f, .88f, 1f, falloff * falloff);
        }
        texture.SetPixels(new Il2CppStructArray<Color>(pixels));
        texture.Apply(false, true);
        return texture;
    }

    internal static void Clear()
    {
        if (root != null) Object.Destroy(root);
        if (spriteMaterial != null) Object.Destroy(spriteMaterial);
        if (glowSprite != null) Object.Destroy(glowSprite);
        if (glowTexture != null) Object.Destroy(glowTexture);
        for (int i = 0; i < groups.Length; i++) groups[i] = null;
        for (int i = 0; i < whirl.Length; i++) whirl[i] = null;
        for (int i = 0; i < arcs.Length; i++) arcs[i] = null;
        root = null;
        owner = null;
        chargeGlow = null;
        fieldA = null;
        fieldB = null;
        camera = null;
        arcUnitScale = null;
        nextAnimation = 0f;
        glowSprite = null;
        glowTexture = null;
        spriteMaterial = null;
        unavailable = false;
        // OrbArt owns the cached generated textures and keeps them for later buff activations.
    }

    internal static string Inspect()
    {
        bool temporary = root == null;
        try
        {
            if (temporary) Create(null);
            return "Generated Lagon VFX initialized: " + whirl.Length + " wind swirl layers (Tempest), a charge glow with "
                + arcs.Length + " flickering arcs (Conduit) and a crossfaded lightning field (Grounding). Shader="
                + spriteMaterial.shader.name;
        }
        finally { if (temporary) Clear(); }
    }
}
