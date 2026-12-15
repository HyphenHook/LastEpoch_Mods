using System;
using Il2Cpp;
using LastEpoch_Hud.Scripts;
using LastEpoch_Hud.Scripts.Mods.Character.Argentus;
using LastEpoch_Hud.Scripts.Mods.Items.Crafting;
using LastEpoch_Hud.Scripts.Mods.Items.Jewels;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LastEpoch_Hud.Presentation.Overlays;

/// <summary>
/// The looks of Devoted Eclipse. Power of Solarum (solar infusion): a sun corona turns on the ground beneath you.
/// Fragment of Heorot: a very light frost mist lies around you, with a few ice glints. Arrogance of Osprix: when it takes hold, a war banner of
/// glory rises over your head and fades away,
/// every time the item takes hold again (equipped, or arriving in a new zone).
/// </summary>
internal static class ArgentusEffects
{
    private const int Mists = 7, Glints = 9;
    private const float BannerSeconds = 2.5f;
    private static readonly SpriteRenderer[] mists = new SpriteRenderer[Mists], glints = new SpriteRenderer[Glints];
    private static SpriteRenderer ring, ringBase, ringGlow, banner;
    private static GameObject root;
    private static Material material, additive;
    private static Sprite dot;
    private static float ringShown, frostShown, bannerStart = -100f;
    private static bool wornBefore, unavailable;

    internal static void Tick()
    {
        var player = Refs_Manager.player_actor;
        bool alive = Scenes.IsGameScene() && !player.IsNullOrDestroyed() && !player.health.IsNullOrDestroyed() && player.health.currentHealth > 0;
        if (!alive)
        {
            Clear();
            return;
        }
        bool solarum = ArgentusBuffs.IsActive(player, ArgentusBuffKind.Solarum);
        bool heorot = ArgentusBuffs.IsActive(player, ArgentusBuffKind.Heorot);
        // By the worn item, not the status: that changes the moment the item is taken off or put on.
        WatchOsprix((DevotedEclipse.WornMask & (1 << (int)ArgentusBuffKind.Osprix)) != 0);
        bool announcing = Time.time - bannerStart < BannerSeconds;
        var camera = Camera.main;
        if (!unavailable && camera != null && (solarum || heorot || announcing) && root == null)
        {
            try { Create(); }
            catch (Exception ex)
            {
                Clear();
                unavailable = true;
                Main.logger_instance?.Warning("Devoted Eclipse effects: " + ex.Message);
            }
        }
        if (root == null || camera == null) return;
        var facing = camera.transform.rotation;
        Vector3 feet = player.position();
        DrawRing(solarum, feet);
        DrawFrost(heorot, feet, facing);
        DrawBanner(feet, facing);
    }

    private static void WatchOsprix(bool worn)
    {
        if (worn && !wornBefore)
        {
            bannerStart = Time.time;
            Main.logger_instance?.Msg("Arrogance of Osprix: banner raised.");
        }
        if (!worn) bannerStart = -100f;
        wornBefore = worn;
    }

    private static void DrawRing(bool on, Vector3 feet)
    {
        ringShown = Mathf.MoveTowards(ringShown, on ? 1f : 0f, Time.deltaTime * 2f);
        ring.enabled = ringBase.enabled = ringGlow.enabled = ringShown > 0f;
        if (!ring.enabled) return;
        float breathe = .5f + .5f * Mathf.Sin(Time.time * 2.2f);
        var turn = Quaternion.Euler(90, Time.time * 35f, 0);
        // A solid orange body keeps the ring readable on bright ground, where light alone washes out.
        ringBase.transform.position = feet + Vector3.up * .1f;
        ringBase.transform.rotation = turn;
        GasparSprites.SetWidth(ringBase, 3.4f);
        ringBase.color = new Color(1f, .42f, .04f, ringShown);
        ring.transform.position = feet + Vector3.up * .11f;
        ring.transform.rotation = turn;
        GasparSprites.SetWidth(ring, 3.3f);
        ring.color = new Color(1f, .95f, .7f, ringShown);
        // A second corona turning the other way makes the fire look alive.
        ringGlow.transform.position = feet + Vector3.up * .12f;
        ringGlow.transform.rotation = Quaternion.Euler(90, -Time.time * 18f, 0);
        GasparSprites.SetWidth(ringGlow, 3.6f + .15f * breathe);
        ringGlow.color = new Color(1f, .62f, .15f, (.6f + .25f * breathe) * ringShown);
    }

    // Thin vapour that forms low around the character, creeps outward and melts away, with tiny ice glints sinking through it.
    private static void DrawFrost(bool on, Vector3 feet, Quaternion facing)
    {
        frostShown = Mathf.MoveTowards(frostShown, on ? 1f : 0f, Time.deltaTime);
        for (int i = 0; i < Mists; i++)
        {
            var mist = mists[i];
            mist.enabled = frostShown > 0f;
            if (!mist.enabled) continue;
            float cycle = Time.time * (.16f + .05f * Hash(i)) + i / (float)Mists;
            int round = Mathf.FloorToInt(cycle);
            float life = cycle - round;
            float angle = Hash(round * 13 + i * 7) * Mathf.PI * 2f;
            float radius = .2f + .65f * life;
            float height = .15f + .5f * Hash(round * 5 + i * 11);
            mist.transform.position = feet + new Vector3(Mathf.Cos(angle) * radius, height + .1f * life, Mathf.Sin(angle) * radius);
            mist.transform.rotation = facing;
            mist.flipX = (round + i) % 2 == 0;
            GasparSprites.SetWidth(mist, 1.3f + .7f * life);
            mist.color = new Color(1f, 1f, 1f, .2f * Mathf.Sin(life * Mathf.PI) * frostShown);
        }
        for (int i = 0; i < Glints; i++)
        {
            var glint = glints[i];
            glint.enabled = frostShown > 0f;
            if (!glint.enabled) continue;
            float cycle = Time.time * (.28f + .14f * Hash(i + 40)) + Hash(i + 50);
            int round = Mathf.FloorToInt(cycle);
            float life = cycle - round;
            float angle = Hash(round * 17 + i * 3) * Mathf.PI * 2f;
            float radius = .3f + .6f * Hash(round * 19 + i * 5);
            float height = .4f + 1.2f * Hash(round * 23 + i * 9) - .35f * life;
            glint.transform.position = feet + new Vector3(Mathf.Cos(angle) * radius, height, Mathf.Sin(angle) * radius);
            glint.transform.rotation = facing;
            GasparSprites.SetWidth(glint, .07f + .05f * Hash(i + 60));
            float twinkle = .5f + .5f * Mathf.Sin(Time.time * 6f + i * 1.9f);
            glint.color = new Color(.8f, .94f, 1f, .7f * Mathf.Sin(life * Mathf.PI) * twinkle * frostShown);
        }
    }

    private static float Hash(int n) => Mathf.Repeat(Mathf.Sin(n * 12.9898f) * 43758.5453f, 1f);

    // Rises from the head, holds, then fades.
    private static void DrawBanner(Vector3 feet, Quaternion facing)
    {
        float age = Time.time - bannerStart;
        banner.enabled = age >= 0f && age < BannerSeconds;
        if (!banner.enabled) return;
        float arrive = Mathf.Clamp01(age / .25f), leave = Mathf.Clamp01((BannerSeconds - age) / .5f);
        float ease = 1f - (1f - arrive) * (1f - arrive);
        banner.transform.position = feet + Vector3.up * (2.3f + .7f * ease + .15f * age / BannerSeconds);
        banner.transform.rotation = facing;
        GasparSprites.SetWidth(banner, 2.1f * (.7f + .3f * ease));
        banner.color = new Color(1f, 1f, 1f, arrive * leave);
    }

    private static void Create()
    {
        var ringSprite = OrbArt.Named("argentus_ring");
        var mistSprite = OrbArt.Named("argentus_mist");
        var bannerSprite = OrbArt.Named("argentus_banner");
        if (ringSprite == null || mistSprite == null || bannerSprite == null)
            throw new InvalidOperationException("The Devoted Eclipse effect art is missing.");
        material = GasparSprites.Material(false);
        additive = GasparSprites.Material(true);
        root = new GameObject("Argentus_Effects") { hideFlags = HideFlags.HideAndDontSave };
        ringBase = GasparSprites.Create("Solar_Base", root.transform, ringSprite, material, 0);
        ring = GasparSprites.Create("Solar_Ring", root.transform, ringSprite, material, 1);
        ringGlow = GasparSprites.Create("Solar_Glow", root.transform, ringSprite, additive, 2);
        dot = GasparSprites.Glow();
        for (int i = 0; i < Mists; i++) mists[i] = GasparSprites.Create("Mist_" + i, root.transform, mistSprite, material, 3);
        for (int i = 0; i < Glints; i++) glints[i] = GasparSprites.Create("Glint_" + i, root.transform, dot, additive, 4);
        banner = GasparSprites.Create("Banner", root.transform, bannerSprite, material, 6);
        ring.enabled = ringBase.enabled = ringGlow.enabled = banner.enabled = false;
        foreach (var mist in mists) mist.enabled = false;
        foreach (var glint in glints) glint.enabled = false;
    }

    /// <summary>Removes the objects.</summary>
    internal static void Clear()
    {
        if (root != null) Object.Destroy(root);
        if (material != null) Object.Destroy(material);
        if (additive != null) Object.Destroy(additive);
        Array.Clear(mists);
        Array.Clear(glints);
        if (dot != null)
        {
            Object.Destroy(dot.texture);
            Object.Destroy(dot);
        }
        dot = null;
        ring = ringBase = ringGlow = banner = null;
        root = null;
        material = additive = null;
        ringShown = frostShown = 0f;
        unavailable = false;
        // OrbArt owns the cached generated textures.
    }
}
