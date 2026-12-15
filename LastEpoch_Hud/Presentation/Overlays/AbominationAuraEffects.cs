using System;
using System.Collections.Generic;
using Il2Cpp;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using LastEpoch_Hud.Scripts;
using LastEpoch_Hud.Scripts.Mods.Character.Abomination;
using LastEpoch_Hud.Scripts.Mods.Items.Crafting;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LastEpoch_Hud.Presentation.Overlays;

/// <summary>
/// Amalgamated Soulstone visuals on the character. Amalgamation of Flesh: blood rises from the ground into the character,
/// once, when the buff is first worn, then red particles keep falling around them. Assimilation of Strength: red souls flow into the character once, then the character
/// itself pulsates red. Abomination's Convulsion: a ring of bursting blood pulses outward along the ground.
/// </summary>
internal static class AbominationAuraEffects
{
    private const int DropCount = 46, SoulCount = 12, RainCount = 16;
    private const float BurstSeconds = 1.5f, TravelSeconds = .85f, ChestHeight = 1.05f;
    private const float RingEvery = 1.8f, RingSeconds = 1f, RingSmallest = .6f, RingLargest = 3.2f;
    private const float SoulSeconds = 1.6f, SoulTravelSeconds = 1f, PulseSeconds = 1.6f;
    private const string PulseName = "Abomination_Pulse";
    // The burst plays again only after the buff has been gone this long, so a zone change does not repeat it.
    private const float RearmSeconds = 3f;
    private const float AnimationStep = 1f / 30f;
    private static readonly SpriteRenderer[] drops = new SpriteRenderer[DropCount];
    private static readonly SpriteRenderer[] souls = new SpriteRenderer[SoulCount];
    private static readonly SpriteRenderer[] rain = new SpriteRenderer[RainCount];
    private static SpriteRenderer ring, glow, flash;
    private static Sprite[] dropArt;
    private static Sprite glowSprite;
    private static GameObject root;
    private static Actor owner;
    private static Material material, additive;
    private static Camera camera;
    private static readonly List<GameObject> pulse = new();
    private static Material pulseMaterial;
    private static float nextAnimation, nextPulseScan;
    private static int pulseSignature;
    private static bool unavailable, pulseLogged;

    // Something that plays once when a buff is put on.
    private struct Once
    {
        private bool wornBefore;
        private float missingFor;
        internal float Start;

        internal void Update(bool worn, float now)
        {
            if (worn)
            {
                if (!wornBefore) Start = now;
                wornBefore = true;
                missingFor = 0f;
                return;
            }
            Start = -100f;
            missingFor += Time.deltaTime;
            if (missingFor > RearmSeconds) wornBefore = false;
        }
    }

    private static Once blood = new() { Start = -100f }, inflow = new() { Start = -100f };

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
        bool amalgamation = AbominationBuffs.IsActive(actor, AbominationBuffKind.Amalgamation);
        bool assimilation = AbominationBuffs.IsActive(actor, AbominationBuffKind.Assimilation);
        bool convulsion = AbominationBuffs.IsActive(actor, AbominationBuffKind.Convulsion);
        float now = Time.time;
        blood.Update(amalgamation, now);
        inflow.Update(assimilation, now);
        bool bursting = now - blood.Start < BurstSeconds;
        if (!amalgamation && !assimilation && !convulsion) { Clear(); return; }
        if (unavailable) return;
        if (owner != actor) Clear();
        if (root == null)
        {
            try { Create(actor); }
            catch (Exception ex)
            {
                Clear();
                unavailable = true;
                Main.logger_instance?.Warning("Abomination aura: " + ex.Message);
                return;
            }
        }
        root.transform.position = actor.transform.position;
        if (now < nextAnimation) return;
        nextAnimation = now + AnimationStep;
        if (camera.IsNullOrDestroyed()) camera = Camera.main;
        var facing = camera != null ? camera.transform.rotation : Quaternion.identity;
        AnimateBurst(now - blood.Start, bursting, facing);
        AnimateRain(amalgamation && !bursting, now, facing);
        AnimateSouls(now - inflow.Start, assimilation, facing);
        AnimatePulse(actor, assimilation, now - inflow.Start - SoulSeconds, facing);
        AnimateRing(convulsion, now);
    }

    private static void Create(Actor actor)
    {
        dropArt = OrbArt.Sheet("abomination_blood", 4, 1);
        var soulArt = OrbArt.Named("abomination_soul");
        var ringArt = OrbArt.Named("abomination_ring");
        if (soulArt == null || ringArt == null || Array.Exists(dropArt, f => f == null))
            throw new InvalidOperationException("Generated Abomination textures are missing.");
        owner = actor;
        root = new GameObject("Abomination_Aura") { hideFlags = HideFlags.HideAndDontSave };
        root.transform.position = actor.transform.position;
        material = GasparSprites.Material(false);
        additive = GasparSprites.Material(true);
        glowSprite = GasparSprites.Glow();
        ring = GasparSprites.Create("Convulsion_Ring", root.transform, ringArt, material, 1);
        glow = GasparSprites.Create("Assimilation_Glow", root.transform, glowSprite, additive, 0);
        flash = GasparSprites.Create("Amalgamation_Flash", root.transform, glowSprite, additive, 6);
        for (int i = 0; i < souls.Length; i++)
            souls[i] = GasparSprites.Create("Assimilation_Soul_" + i, root.transform, soulArt, material, 5);
        for (int i = 0; i < rain.Length; i++)
            rain[i] = GasparSprites.Create("Amalgamation_Rain_" + i, root.transform, dropArt[i % dropArt.Length], material, 4);
        for (int i = 0; i < drops.Length; i++)
            drops[i] = GasparSprites.Create("Amalgamation_Drop_" + i, root.transform, dropArt[i % dropArt.Length], material, 4);
        camera = Camera.main;
        nextAnimation = 0f;
    }

    private static float Hash(int n) => Mathf.Repeat(Mathf.Sin(n * 12.9898f) * 43758.5453f, 1f);

    // Where one drop is after this much of its flight: up off the ground first, then pulled into the chest.
    private static Vector3 DropPosition(int i, float t)
    {
        float angle = i * 2.39996f;
        float radius = .45f + 1.35f * Hash(i * 3 + 1);
        var start = new Vector3(Mathf.Cos(angle) * radius, .03f, Mathf.Sin(angle) * radius);
        var rise = start * .75f + Vector3.up * (.9f + .9f * Hash(i * 3 + 2));
        var end = Vector3.up * (ChestHeight + (Hash(i * 3 + 3) - .5f) * .5f);
        float pull = t * t * (3f - 2f * t);
        return Vector3.Lerp(Vector3.Lerp(start, rise, pull), Vector3.Lerp(rise, end, pull), pull);
    }

    private static void AnimateBurst(float age, bool bursting, Quaternion facing)
    {
        for (int i = 0; i < drops.Length; i++)
        {
            var drop = drops[i];
            float t = (age - Hash(i * 5 + 4) * (BurstSeconds - TravelSeconds - .1f)) / TravelSeconds;
            drop.enabled = bursting && t > 0f && t < 1f;
            if (!drop.enabled) continue;
            var position = DropPosition(i, t);
            var heading = Quaternion.Inverse(facing) * (DropPosition(i, t + .04f) - position);
            drop.transform.localPosition = position;
            // The drop's point trails behind it.
            drop.transform.rotation = facing * Quaternion.Euler(0, 0, Mathf.Atan2(heading.y, heading.x) * Mathf.Rad2Deg + 90f);
            GasparSprites.SetWidth(drop, (.09f + .09f * Hash(i * 5 + 1)) * (1f - .5f * t));
            drop.color = new Color(1f, 1f, 1f, Mathf.Clamp01(t * 6f) * Mathf.Clamp01((1f - t) * 5f));
        }
        // The body flares as the blood reaches it.
        float flare = bursting ? Mathf.Clamp01(1f - Mathf.Abs(age - 1.05f) / .4f) : 0f;
        flash.enabled = flare > 0f;
        if (!flash.enabled) return;
        flash.transform.localPosition = Vector3.up * ChestHeight;
        flash.transform.rotation = facing;
        GasparSprites.SetWidth(flash, 2.2f + .8f * flare);
        flash.color = new Color(.85f, .06f, .05f, .7f * flare);
    }

    // Small red drops that keep falling around the character, from above the head to the ground.
    private static void AnimateRain(bool shown, float time, Quaternion facing)
    {
        for (int i = 0; i < rain.Length; i++)
        {
            var drop = rain[i];
            drop.enabled = shown;
            if (!shown) continue;
            float cycle = time * (.6f + .35f * Hash(i * 17 + 2)) + Hash(i * 19 + 5);
            int n = Mathf.FloorToInt(cycle);
            float life = cycle - n;
            int seed = n * 41 + i * 113;
            float angle = Hash(seed) * Mathf.PI * 2f;
            float radius = .15f + .55f * Hash(seed + 1);
            // Speeds up as it falls.
            float height = Mathf.Lerp(1.7f + .5f * Hash(seed + 2), .05f, life * life * .6f + life * .4f);
            drop.transform.localPosition = new Vector3(Mathf.Cos(angle) * radius, height, Mathf.Sin(angle) * radius);
            drop.transform.rotation = facing;
            GasparSprites.SetWidth(drop, .045f + .045f * Hash(seed + 3));
            drop.color = new Color(1f, .75f, .75f, Mathf.Clamp01(life * 5f) * Mathf.Clamp01((1f - life) * 4f) * .9f);
        }
    }

    // Where one soul is after this much of its flight: from around the character, spiralling into the chest.
    private static Vector3 SoulPosition(int i, float t)
    {
        float angle = i * Mathf.PI * 2f / SoulCount + t * 2.2f;
        float pull = t * t;
        float radius = (1.7f + .8f * Hash(i * 7 + 1)) * (1f - pull);
        float height = Mathf.Lerp(.2f + 1.9f * Hash(i * 7 + 2), ChestHeight, pull);
        return new Vector3(Mathf.Cos(angle) * radius, height, Mathf.Sin(angle) * radius);
    }

    private static void AnimateSouls(float age, bool worn, Quaternion facing)
    {
        for (int i = 0; i < souls.Length; i++)
        {
            var soul = souls[i];
            float t = (age - Hash(i * 11 + 2) * (SoulSeconds - SoulTravelSeconds)) / SoulTravelSeconds;
            soul.enabled = worn && t > 0f && t < 1f;
            if (!soul.enabled) continue;
            var position = SoulPosition(i, t);
            var heading = Quaternion.Inverse(facing) * (SoulPosition(i, t + .04f) - position);
            soul.transform.localPosition = position;
            // Head first, tail streaming behind.
            soul.transform.rotation = facing * Quaternion.Euler(0, 0, Mathf.Atan2(heading.y, heading.x) * Mathf.Rad2Deg - 90f);
            GasparSprites.SetWidth(soul, (.34f + .14f * Hash(i * 11 + 3)) * (1f - .6f * t));
            soul.color = new Color(1f, 1f, 1f, Mathf.Clamp01(t * 5f) * Mathf.Clamp01((1f - t) * 5f));
        }
    }

    // After the souls have gone in, the character's own model beats red, with a faint light around it.
    private static void AnimatePulse(Actor actor, bool worn, float age, Quaternion facing)
    {
        bool shown = worn && age > -.3f;
        glow.enabled = shown;
        if (!shown)
        {
            RemovePulse();
            return;
        }
        float beat = .5f - .5f * Mathf.Cos(Mathf.Max(0f, age) / PulseSeconds * Mathf.PI * 2f);
        glow.transform.localPosition = Vector3.up * .95f;
        glow.transform.rotation = facing;
        GasparSprites.SetWidth(glow, 1.9f + .4f * beat);
        glow.color = new Color(.85f, .04f, .03f, .08f + .2f * beat);
        if (Time.time >= nextPulseScan)
        {
            nextPulseScan = Time.time + 1f;
            BuildPulse(actor);
        }
        if (pulseMaterial == null) return;
        var tint = new Color(.75f, .02f, .01f, .06f + .34f * beat);
        pulseMaterial.SetColor("_TintColor", tint);
        pulseMaterial.color = tint;
    }

    // A second copy of each of the character's meshes, drawn additively in red. Rebuilt when the gear changes.
    private static void BuildPulse(Actor actor)
    {
        var found = new List<SkinnedMeshRenderer>();
        int signature = 17;
        foreach (var renderer in actor.gameObject.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (renderer == null || renderer.gameObject.name == PulseName || !renderer.enabled || renderer.sharedMesh == null) continue;
            found.Add(renderer);
            signature = unchecked(signature * 31 + renderer.GetInstanceID() * 7 + renderer.sharedMesh.GetInstanceID());
        }
        if (signature == pulseSignature) return;
        RemovePulse();
        pulseSignature = signature;
        nextPulseScan = Time.time + 1f;
        pulseMaterial ??= GasparSprites.Material(true);
        foreach (var source in found)
        {
            var go = new GameObject(PulseName) { layer = source.gameObject.layer };
            go.transform.SetParent(source.transform, false);
            var copy = go.AddComponent<SkinnedMeshRenderer>();
            copy.sharedMesh = source.sharedMesh;
            copy.bones = source.bones;
            copy.rootBone = source.rootBone;
            copy.localBounds = source.localBounds;
            var materials = new Il2CppReferenceArray<Material>(source.sharedMesh.subMeshCount);
            for (int i = 0; i < materials.Length; i++) materials[i] = pulseMaterial;
            copy.sharedMaterials = materials;
            copy.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            copy.receiveShadows = false;
            pulse.Add(go);
        }
        if (pulseLogged) return;
        pulseLogged = true;
        Main.logger_instance?.Msg("Assimilation of Strength: pulsing " + pulse.Count + " character meshes, shader "
            + pulseMaterial.shader.name);
    }

    private static void RemovePulse()
    {
        foreach (var go in pulse)
            if (go != null) Object.Destroy(go);
        pulse.Clear();
        pulseSignature = 0;
        nextPulseScan = 0f;
    }

    private static void AnimateRing(bool shown, float time)
    {
        float t = Mathf.Repeat(time, RingEvery) / RingSeconds;
        ring.enabled = shown && t < 1f;
        if (!ring.enabled) return;
        // Fast out of the body, slowing and fading at the rim.
        float spread = 1f - (1f - t) * (1f - t);
        ring.transform.localPosition = Vector3.up * .06f;
        ring.transform.localRotation = Quaternion.Euler(90, Mathf.FloorToInt(time / RingEvery) * 73f, 0);
        GasparSprites.SetWidth(ring, Mathf.Lerp(RingSmallest, RingLargest, spread));
        ring.color = new Color(1f, 1f, 1f, .8f * Mathf.Clamp01(t * 8f) * (1f - t));
    }

    /// <summary>Removes the objects. Whether the burst has played is kept, so a zone change does not repeat it.</summary>
    internal static void Clear()
    {
        RemovePulse();
        if (pulseMaterial != null) Object.Destroy(pulseMaterial);
        pulseMaterial = null;
        if (root != null) Object.Destroy(root);
        if (material != null) Object.Destroy(material);
        if (additive != null) Object.Destroy(additive);
        if (glowSprite != null)
        {
            Object.Destroy(glowSprite.texture);
            Object.Destroy(glowSprite);
        }
        for (int i = 0; i < drops.Length; i++) drops[i] = null;
        for (int i = 0; i < souls.Length; i++) souls[i] = null;
        for (int i = 0; i < rain.Length; i++) rain[i] = null;
        ring = glow = flash = null;
        glowSprite = null;
        material = additive = null;
        root = null;
        owner = null;
        camera = null;
        unavailable = false;
        // OrbArt owns the cached generated textures.
    }
}
