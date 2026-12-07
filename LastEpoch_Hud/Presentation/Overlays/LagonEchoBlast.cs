using System;
using Il2Cpp;
using LastEpoch_Hud.Scripts;
using LastEpoch_Hud.Scripts.Mods.Character.Lagon;
using LastEpoch_Hud.Scripts.Mods.Items.Crafting;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace LastEpoch_Hud.Presentation.Overlays;

/// <summary>
/// The small electric blast on an enemy when Lagon's Tempest echo lands: a few short arcs fly outward from one point and fade.
/// A fixed pool of sprites is reused, so a blast costs no allocation.
/// </summary>
internal static class LagonEchoBlast
{
    private const int PoolSize = 8, ArcsPerBlast = 6;
    private const float Life = .4f, StartLength = .2f, EndLength = .55f, Reach = .38f, TowardCamera = .6f, Height = .85f;
    private const float FlashStart = .25f, FlashEnd = .8f;
    private static readonly Blast[] pool = new Blast[PoolSize];
    private static Sprite[] frames;
    private static float[] unitScale;
    private static Material material;
    private static Texture2D glowTexture;
    private static Sprite glowSprite;
    private static GameObject root;
    private static bool unavailable;

    private sealed class Blast
    {
        internal readonly SpriteRenderer[] Arcs = new SpriteRenderer[ArcsPerBlast];
        internal readonly Vector3[] Direction = new Vector3[ArcsPerBlast];
        internal SpriteRenderer Flash;
        internal Vector3 Origin;
        internal float Start;
        internal bool Active;
    }

    internal static void Tick()
    {
        if (!Scenes.IsGameScene())
        {
            LagonCombat.EchoBlasts.Clear();
            Clear();
            return;
        }
        var camera = Camera.main;
        if (!unavailable && camera != null && LagonCombat.EchoBlasts.Count > 0)
        {
            try
            {
                if (root == null) Create();
                foreach (var position in LagonCombat.EchoBlasts) Spawn(position, camera);
            }
            catch (Exception ex)
            {
                unavailable = true;
                Main.logger_instance?.Warning("Lagon echo blast: " + ex.Message);
            }
        }
        LagonCombat.EchoBlasts.Clear();
        if (root == null) return;
        float now = Time.time;
        foreach (var blast in pool)
        {
            if (blast == null || !blast.Active) continue;
            float t = (now - blast.Start) / Life;
            if (t >= 1f) { Hide(blast); continue; }
            float fade = (1f - t) * (1f - t);
            blast.Flash.transform.position = blast.Origin;
            float flash = Mathf.Lerp(FlashStart, FlashEnd, Mathf.Sqrt(t));
            blast.Flash.transform.localScale = new Vector3(flash, flash, flash) / blast.Flash.sprite.bounds.size.x;
            blast.Flash.color = new Color(.7f, .88f, 1f, .9f * (1f - t) * (1f - t) * (1f - t));
            float length = Mathf.Lerp(StartLength, EndLength, Mathf.Sqrt(t));
            for (int i = 0; i < ArcsPerBlast; i++)
            {
                var arc = blast.Arcs[i];
                float scale = length * unitScale[i % unitScale.Length];
                arc.transform.localScale = new Vector3(scale, scale, scale);
                arc.transform.position = blast.Origin + blast.Direction[i] * (Reach * Mathf.Sqrt(t) + length * .5f);
                arc.color = new Color(.9f, .97f, 1f, Mathf.Min(1f, fade * 1.4f));
            }
        }
    }

    private static void Create()
    {
        frames = OrbArt.Sheet("lagon_arcs", 2, 2);
        if (frames == null || frames.Length != 4 || Array.Exists(frames, frame => frame == null))
            throw new InvalidOperationException("Generated Lagon arc textures are missing.");
        unitScale = new float[frames.Length];
        for (int i = 0; i < frames.Length; i++) unitScale[i] = 1f / frames[i].bounds.size.y;
        var shader = Shader.Find("Sprites/Default");
        if (shader == null || !shader.isSupported) throw new InvalidOperationException("No supported sprite shader is loaded.");
        material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        root = new GameObject("Lagon_EchoBlast") { hideFlags = HideFlags.HideAndDontSave };
        glowTexture = CreateGlowTexture();
        glowSprite = Sprite.Create(glowTexture, new Rect(0, 0, glowTexture.width, glowTexture.height), new Vector2(.5f, .5f), 64f);
        glowSprite.hideFlags = HideFlags.HideAndDontSave;
        for (int b = 0; b < PoolSize; b++)
        {
            var blast = new Blast();
            var flashObject = new GameObject("Flash");
            flashObject.transform.SetParent(root.transform, false);
            blast.Flash = flashObject.AddComponent<SpriteRenderer>();
            blast.Flash.sprite = glowSprite;
            blast.Flash.sharedMaterial = material;
            blast.Flash.shadowCastingMode = ShadowCastingMode.Off;
            blast.Flash.receiveShadows = false;
            blast.Flash.sortingOrder = 2;
            blast.Flash.enabled = false;
            for (int i = 0; i < ArcsPerBlast; i++)
            {
                var go = new GameObject("Arc");
                go.transform.SetParent(root.transform, false);
                var renderer = go.AddComponent<SpriteRenderer>();
                renderer.sprite = frames[i % frames.Length];
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.sortingOrder = 3;
                renderer.enabled = false;
                blast.Arcs[i] = renderer;
            }
            pool[b] = blast;
        }
    }

    private static void Spawn(Vector3 position, Camera camera)
    {
        Blast chosen = null;
        foreach (var blast in pool)
        {
            if (!blast.Active) { chosen = blast; break; }
            if (chosen == null || blast.Start < chosen.Start) chosen = blast;
        }
        Quaternion facing = camera.transform.rotation;
        chosen.Flash.transform.rotation = facing;
        chosen.Flash.enabled = true;
        // In front of the enemy, so its model never hides the blast.
        chosen.Origin = position + Vector3.up * Height - camera.transform.forward * TowardCamera;
        chosen.Start = Time.time;
        chosen.Active = true;
        float turn = UnityEngine.Random.value * 360f;
        for (int i = 0; i < ArcsPerBlast; i++)
        {
            float angle = turn + i * (360f / ArcsPerBlast) + UnityEngine.Random.Range(-20f, 20f);
            var turnBy = Quaternion.Euler(0, 0, angle);
            chosen.Direction[i] = facing * (turnBy * Vector3.up);
            var arc = chosen.Arcs[i];
            arc.sprite = frames[UnityEngine.Random.Range(0, frames.Length)];
            arc.transform.rotation = facing * turnBy;
            arc.enabled = true;
        }
    }

    private static void Hide(Blast blast)
    {
        blast.Active = false;
        foreach (var arc in blast.Arcs) arc.enabled = false;
        blast.Flash.enabled = false;
    }

    private static Texture2D CreateGlowTexture()
    {
        var texture = new Texture2D(64, 64, TextureFormat.RGBA32, false)
        {
            name = "Echo_Flash", hideFlags = HideFlags.HideAndDontSave,
            wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
        };
        var pixels = new Color[64 * 64];
        for (int y = 0; y < 64; y++)
        for (int x = 0; x < 64; x++)
        {
            float dx = (x + .5f) / 32f - 1;
            float dy = (y + .5f) / 32f - 1;
            float falloff = Mathf.Clamp01(1 - Mathf.Sqrt(dx * dx + dy * dy));
            pixels[y * 64 + x] = new Color(.8f, .93f, 1f, falloff * falloff);
        }
        texture.SetPixels(new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Color>(pixels));
        texture.Apply(false, true);
        return texture;
    }

    internal static void Clear()
    {
        if (root != null) Object.Destroy(root);
        if (material != null) Object.Destroy(material);
        if (glowSprite != null) Object.Destroy(glowSprite);
        if (glowTexture != null) Object.Destroy(glowTexture);
        root = null;
        material = null;
        glowSprite = null;
        glowTexture = null;
        unavailable = false;
        for (int i = 0; i < pool.Length; i++) pool[i] = null;
        // OrbArt owns the cached generated textures.
    }
}
