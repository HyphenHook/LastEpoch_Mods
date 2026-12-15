using System;
using Il2Cpp;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using LastEpoch_Hud.Scripts;
using LastEpoch_Hud.Scripts.Mods.Items.Crafting;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace LastEpoch_Hud.Presentation.Overlays;

/// <summary>
/// What the falling sun of Heart of Solarum leaves behind it: a straight tapering streak of light (a Unity trail), fire
/// that hangs in the air and burns out, and sparks thrown off.
/// </summary>
internal static class SunTrail
{
    private static GameObject root;
    private static TrailRenderer streak, heart;
    private static ParticleSystem fire, sparks;
    private static Material light, flame, spark;
    private static Sprite dot;
    private static bool failed;

    /// <summary>Moves the head of the trail to the sun. When it is no longer falling, what is left burns out by itself.</summary>
    internal static void Follow(Vector3 sun, bool falling)
    {
        if (failed) return;
        try
        {
            if (root == null)
            {
                if (!falling) return;
                Create(sun);
            }
            root.transform.position = sun;
            streak.emitting = falling;
            heart.emitting = falling;
            if (falling)
            {
                if (!fire.isEmitting) fire.Play();
                if (!sparks.isEmitting) sparks.Play();
            }
            else
            {
                if (fire.isEmitting) fire.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                if (sparks.isEmitting) sparks.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }
        catch (Exception ex)
        {
            failed = true;
            Clear();
            Main.logger_instance?.Warning("Heart of Solarum sun trail: " + ex.Message);
        }
    }

    private static void Create(Vector3 at)
    {
        var puff = OrbArt.Named("rahyeh_flamepuff");
        if (puff == null) throw new InvalidOperationException("The flame texture is missing.");
        dot = GasparSprites.Glow();
        light = GasparSprites.Material(true);
        light.mainTexture = Texture2D.whiteTexture;
        flame = GasparSprites.Material(true);
        flame.mainTexture = puff.texture;
        spark = GasparSprites.Material(true);
        spark.mainTexture = dot.texture;
        root = new GameObject("Rahyeh_Sun_Trail") { hideFlags = HideFlags.HideAndDontSave };
        root.transform.position = at;
        streak = Streak("Outer", 1.9f, .45f, new Color(1f, .7f, .15f), new Color(1f, .3f, 0f), .55f);
        heart = Streak("Inner", .7f, .28f, new Color(1f, 1f, .85f), new Color(1f, .7f, .1f), .95f);
        fire = Emitter("Fire", flame, 6);
        var main = fire.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(.3f, .6f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(.1f, .5f);
        main.startSize = new ParticleSystem.MinMaxCurve(1f, 1.9f);
        main.startRotation = new ParticleSystem.MinMaxCurve(-.3f, .3f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, .62f, .08f, .9f), new Color(1f, .9f, .4f, 1f));
        main.maxParticles = 120;
        var emission = fire.emission;
        emission.rateOverTime = new ParticleSystem.MinMaxCurve(90f);
        var shape = fire.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = .3f;
        Fade(fire, new Color(1f, .45f, .05f));
        var shrink = fire.sizeOverLifetime;
        shrink.enabled = true;
        shrink.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1f, 1, .15f));
        fire.Play();
        sparks = Emitter("Sparks", spark, 7);
        var thrown = sparks.main;
        thrown.startLifetime = new ParticleSystem.MinMaxCurve(.5f, 1.1f);
        thrown.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3.5f);
        thrown.startSize = new ParticleSystem.MinMaxCurve(.08f, .2f);
        thrown.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, .7f, .1f, 1f), new Color(1f, .95f, .6f, 1f));
        thrown.gravityModifier = new ParticleSystem.MinMaxCurve(.35f);
        thrown.maxParticles = 140;
        var rate = sparks.emission;
        rate.rateOverTime = new ParticleSystem.MinMaxCurve(80f);
        var from = sparks.shape;
        from.shapeType = ParticleSystemShapeType.Sphere;
        from.radius = .5f;
        Fade(sparks, new Color(1f, .4f, 0f));
        sparks.Play();
    }

    private static TrailRenderer Streak(string name, float width, float seconds, Color head, Color end, float alpha)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root.transform, false);
        var trail = go.AddComponent<TrailRenderer>();
        trail.sharedMaterial = light;
        trail.time = seconds;
        trail.minVertexDistance = .05f;
        trail.startWidth = width;
        trail.endWidth = 0f;
        trail.shadowCastingMode = ShadowCastingMode.Off;
        trail.receiveShadows = false;
        trail.sortingOrder = 5;
        var colours = new Gradient();
        colours.SetKeys(new Il2CppStructArray<GradientColorKey>(new[] { new GradientColorKey(head, 0), new GradientColorKey(end, 1) }),
            new Il2CppStructArray<GradientAlphaKey>(new[] { new GradientAlphaKey(alpha, 0), new GradientAlphaKey(0, 1) }));
        trail.colorGradient = colours;
        return trail;
    }

    private static ParticleSystem Emitter(string name, Material material, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root.transform, false);
        var system = go.AddComponent<ParticleSystem>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = system.main;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.sortingOrder = order;
        return system;
    }

    private static void Fade(ParticleSystem system, Color end)
    {
        var colours = new Gradient();
        colours.SetKeys(new Il2CppStructArray<GradientColorKey>(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(end, 1) }),
            new Il2CppStructArray<GradientAlphaKey>(new[]
            {
                new GradientAlphaKey(1, 0), new GradientAlphaKey(.7f, .5f), new GradientAlphaKey(0, 1),
            }));
        var over = system.colorOverLifetime;
        over.enabled = true;
        over.color = new ParticleSystem.MinMaxGradient(colours);
    }

    internal static void Clear()
    {
        if (root != null) Object.Destroy(root);
        if (light != null) Object.Destroy(light);
        if (flame != null) Object.Destroy(flame);
        if (spark != null) Object.Destroy(spark);
        if (dot != null)
        {
            Object.Destroy(dot.texture);
            Object.Destroy(dot);
        }
        root = null;
        streak = heart = null;
        fire = sparks = null;
        light = flame = spark = null;
        dot = null;
    }
}
