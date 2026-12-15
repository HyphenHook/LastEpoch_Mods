using System;
using LastEpoch_Hud.Scripts;
using LastEpoch_Hud.Scripts.Mods.Character.Gaspar;
using LastEpoch_Hud.Scripts.Mods.Items.Crafting;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LastEpoch_Hud.Presentation.Overlays;

/// <summary>
/// Gaspar's Divergence explosion: a three-element blast facing the camera, its shockwave on the ground and a short flash.
/// A fixed pool of sprites is reused, so a chain of explosions costs no allocation.
/// </summary>
internal static class GasparBurstEffects
{
    private const int PoolSize = 24;
    private const float Life = .55f, BlastWidth = 5.2f, GroundWidth = 7.5f, Height = .9f, TowardCamera = .8f;
    private static readonly Blast[] pool = new Blast[PoolSize];
    private static Sprite[] frames;
    private static Sprite glowSprite;
    private static Material material, additive;
    private static GameObject root;
    private static bool unavailable;

    private sealed class Blast
    {
        internal SpriteRenderer Body, Shine, Ground, Flash;
        internal Vector3 Origin;
        internal float Start, Turn;
        internal bool Active;
    }

    internal static void Tick()
    {
        if (!Scenes.IsGameScene())
        {
            GasparCombat.Blasts.Clear();
            Clear();
            return;
        }
        var camera = Camera.main;
        if (!unavailable && camera != null && GasparCombat.Blasts.Count > 0)
        {
            try
            {
                if (root == null) Create();
                // A chain can set off dozens at once; more than the pool holds would only replace each other unseen.
                for (int i = 0; i < GasparCombat.Blasts.Count && i < PoolSize; i++) Spawn(GasparCombat.Blasts[i]);
            }
            catch (Exception ex)
            {
                unavailable = true;
                Main.logger_instance?.Warning("Gaspar explosion effect: " + ex.Message);
            }
        }
        GasparCombat.Blasts.Clear();
        if (root == null || camera == null) return;
        float now = Time.time;
        foreach (var blast in pool)
        {
            if (blast == null || !blast.Active) continue;
            float t = (now - blast.Start) / Life;
            if (t >= 1f) { Show(blast, false); continue; }
            Animate(blast, t, camera);
        }
    }

    private static void Animate(Blast blast, float t, Camera camera)
    {
        var frame = frames[Mathf.Min(frames.Length - 1, Mathf.FloorToInt(Mathf.Pow(t, .45f) * frames.Length))];
        var facing = camera.transform.rotation * Quaternion.Euler(0, 0, blast.Turn);
        var centre = blast.Origin + Vector3.up * Height - camera.transform.forward * TowardCamera;
        float punch = 1f + .25f * Mathf.Sqrt(t);

        blast.Body.sprite = blast.Shine.sprite = blast.Ground.sprite = frame;
        blast.Body.transform.position = blast.Shine.transform.position = centre;
        blast.Body.transform.rotation = blast.Shine.transform.rotation = facing;
        GasparSprites.SetWidth(blast.Body, BlastWidth * punch);
        GasparSprites.SetWidth(blast.Shine, BlastWidth * punch * .9f);
        blast.Body.color = Color.white;
        blast.Shine.color = new Color(1f, 1f, 1f, .45f * (1f - t));

        blast.Ground.transform.position = blast.Origin + Vector3.up * .08f;
        blast.Ground.transform.rotation = Quaternion.Euler(90, -blast.Turn * 2f, 0);
        GasparSprites.SetWidth(blast.Ground, GroundWidth * punch);
        blast.Ground.color = new Color(1f, 1f, 1f, .45f * (1f - t));

        float flash = Mathf.Max(0f, 1f - t * 3.5f);
        blast.Flash.transform.position = centre;
        blast.Flash.transform.rotation = camera.transform.rotation;
        GasparSprites.SetWidth(blast.Flash, 2.5f + 4f * Mathf.Sqrt(t));
        blast.Flash.color = new Color(1f, .88f, .72f, .85f * flash * flash);
    }

    private static void Create()
    {
        frames = OrbArt.Sheet("gaspar_burst", 4, 4);
        if (frames == null || Array.Exists(frames, f => f == null))
            throw new InvalidOperationException("The generated Gaspar explosion is missing.");
        material = GasparSprites.Material(false);
        additive = GasparSprites.Material(true);
        glowSprite = GasparSprites.Glow();
        root = new GameObject("Gaspar_Explosions") { hideFlags = HideFlags.HideAndDontSave };
        for (int i = 0; i < PoolSize; i++)
        {
            var blast = new Blast
            {
                Ground = GasparSprites.Create("Shockwave", root.transform, frames[0], additive, 1),
                Body = GasparSprites.Create("Blast", root.transform, frames[0], material, 4),
                Shine = GasparSprites.Create("Shine", root.transform, frames[0], additive, 5),
                Flash = GasparSprites.Create("Flash", root.transform, glowSprite, additive, 6),
            };
            Show(blast, false);
            pool[i] = blast;
        }
    }

    private static void Spawn(Vector3 position)
    {
        Blast chosen = null;
        foreach (var blast in pool)
        {
            if (!blast.Active) { chosen = blast; break; }
            if (chosen == null || blast.Start < chosen.Start) chosen = blast;
        }
        chosen.Origin = position;
        chosen.Start = Time.time;
        chosen.Turn = UnityEngine.Random.Range(0f, 360f);
        Show(chosen, true);
    }

    private static void Show(Blast blast, bool shown)
    {
        blast.Active = shown;
        blast.Body.enabled = blast.Shine.enabled = blast.Ground.enabled = blast.Flash.enabled = shown;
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
        root = null;
        material = additive = null;
        glowSprite = null;
        unavailable = false;
        for (int i = 0; i < pool.Length; i++) pool[i] = null;
        // OrbArt owns the cached generated textures.
    }
}
