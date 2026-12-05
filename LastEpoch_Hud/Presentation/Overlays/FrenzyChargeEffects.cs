using System.Collections.Generic;
using Il2Cpp;
using LastEpoch_Hud.Scripts;
using LastEpoch_Hud.Scripts.Mods.Character.Frenzy;
using LastEpoch_Hud.Scripts.Mods.Items.Crafting;
using UnityEngine;
using UnityEngine.Rendering;

namespace LastEpoch_Hud.Presentation.Overlays;

internal static class FrenzyChargeEffects
{
    private const float OrbitRadius = 0.7f;
    private const float OrbitHeight = 1.1f;
    private const float DegreesPerSecond = 150f;
    private const float OrbSize = 0.24f;

    private static readonly List<SpriteRenderer> orbs = new();
    private static GameObject root;
    private static Actor owner;
    private static Sprite icon;
    private static Material orbMaterial;

    internal static Sprite Icon
    {
        get
        {
            if (icon == null)
                icon = OrbArt.Named("frenzy_charge");
            return icon;
        }
    }

    internal static bool OwnsIcon(Sprite sprite) => icon != null && sprite == icon;

    internal static void Tick()
    {
        var player = Refs_Manager.player_data;
        var actor = Refs_Manager.player_actor;
        if (
            !Scenes.IsGameScene()
            || player.IsNullOrDestroyed()
            || !player.IsOffline
            || actor.IsNullOrDestroyed()
            || actor.health.IsNullOrDestroyed()
            || actor.health.currentHealth <= 0f
        )
        {
            Clear();
            return;
        }

        if (owner != actor || root == null)
            Clear();

        int stacks = FrenzyCharges.Count(actor);
        if (stacks <= 0)
        {
            if (root != null && root.activeSelf)
                root.SetActive(false);
            return;
        }

        Sprite sprite = Icon;
        if (sprite == null)
            return;

        if (root == null)
        {
            root = new GameObject("Frenzy_Charge_Orbit") { hideFlags = HideFlags.HideAndDontSave };
            owner = actor;
            var shader = Shader.Find("Sprites/Default");
            if (shader != null && shader.isSupported)
                orbMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        }

        root.transform.position = actor.transform.position;
        while (orbs.Count < stacks)
            orbs.Add(CreateOrb(sprite));

        var camera = Camera.main;
        Quaternion facing = camera != null ? camera.transform.rotation : Quaternion.identity;
        float rotation = Mathf.Repeat(Time.time * DegreesPerSecond, 360f);
        float spacing = 360f / stacks;
        for (int i = 0; i < orbs.Count; i++)
        {
            var orb = orbs[i];
            bool active = i < stacks;
            if (orb.gameObject.activeSelf != active)
                orb.gameObject.SetActive(active);
            if (!active)
                continue;

            float angle = (rotation + i * spacing) * Mathf.Deg2Rad;
            orb.transform.localPosition = new Vector3(
                OrbitRadius * Mathf.Cos(angle),
                OrbitHeight + 0.12f * Mathf.Sin(angle),
                OrbitRadius * Mathf.Sin(angle)
            );
            orb.transform.rotation = facing;
        }

        if (!root.activeSelf)
            root.SetActive(true);
    }

    private static SpriteRenderer CreateOrb(Sprite sprite)
    {
        var orb = new GameObject("Frenzy_Charge_Orb");
        orb.transform.SetParent(root.transform, false);
        orb.transform.localScale = Vector3.one * (OrbSize / sprite.bounds.size.y);
        var renderer = orb.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        if (orbMaterial != null)
            renderer.sharedMaterial = orbMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return renderer;
    }

    internal static void Clear()
    {
        if (root != null)
        {
            root.SetActive(false);
            Object.Destroy(root);
        }
        orbs.Clear();
        if (orbMaterial != null)
            Object.Destroy(orbMaterial);
        orbMaterial = null;
        root = null;
        owner = null;
    }
}
