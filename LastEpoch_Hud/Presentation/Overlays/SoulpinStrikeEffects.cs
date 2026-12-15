using System;
using Il2Cpp;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using LastEpoch_Hud.Scripts;
using LastEpoch_Hud.Scripts.Mods.Character.Uhkeiros;
using LastEpoch_Hud.Scripts.Mods.Items.Crafting;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace LastEpoch_Hud.Presentation.Overlays;

/// <summary>
/// Soulpin’s burst: a great bone pin plunges straight down onto the enemy and nails it to the ground. It stands upright in
/// the world, quivers where it struck and stays with the enemy for a moment, soul fire burning round it, while a shock ring
/// runs out and shards fly. The fall takes as long as the damage is delayed, so the hit lands with the pin.
/// </summary>
internal static class SoulpinStrikeEffects
{
    private const int PoolSize = 12;
    private const float Fall = UhkeirosCombat.StrikeSeconds, Hold = .9f, Fade = .35f;
    private const float DropHeight = 7f, Length = 3.4f, Sunk = .3f, TowardCamera = .45f;
    private static readonly Color Soul = new(.35f, 1f, .6f, 1f);
    private static readonly Strike[] pool = new Strike[PoolSize];

    private const int Tongues = 6;
    private static Sprite puffSprite;
    private static Sprite pinSprite, burstSprite, glowSprite;
    private static Material material, additive, streak, flame, spark;
    private static GameObject root;
    private static bool unavailable;

    private sealed class Strike
    {
        internal GameObject Root;
        internal SpriteRenderer Pin, Aura, Ring, Mark, Ground, Flash;
        internal TrailRenderer Trail;
        internal SpriteRenderer[] Licks;
        internal ParticleSystem Shards, Flames;
        internal Actor Enemy;
        internal Vector3 Foot;
        internal float Start;
        internal bool Active, Landed;
    }

    internal static void Tick()
    {
        if (!Scenes.IsGameScene())
        {
            UhkeirosCombat.Pins.Clear();
            Clear();
            return;
        }
        var camera = Camera.main;
        if (camera == null || unavailable)
        {
            UhkeirosCombat.Pins.Clear();
            return;
        }
        try
        {
            if (UhkeirosCombat.Pins.Count > 0)
            {
                if (root == null) Create();
                foreach (var enemy in UhkeirosCombat.Pins)
                    if (!enemy.IsNullOrDestroyed()) Spawn(enemy);
                UhkeirosCombat.Pins.Clear();
            }
            if (root == null) return;
            var flat = camera.transform.forward;
            flat.y = 0f;
            flat = flat.sqrMagnitude > .01f ? flat.normalized : Vector3.forward;
            foreach (var strike in pool)
                if (strike != null && strike.Active) Draw(strike, camera.transform.rotation, flat);
        }
        catch (Exception ex)
        {
            unavailable = true;
            Clear();
            Main.logger_instance?.Warning("Soulpin strike effect: " + ex.Message);
        }
    }

    private static SpriteRenderer[] Flames(Transform parent, int order)
    {
        var tongues = new SpriteRenderer[Tongues];
        for (int i = 0; i < Tongues; i++) tongues[i] = GasparSprites.Create("Lick", parent, puffSprite, additive, order);
        return tongues;
    }

    // Tongues of soul fire that keep rising off both sides of a pin, each at its own pace. “point” is the pin’s point.
    private static void Lick(SpriteRenderer[] tongues, Vector3 point, Quaternion lean, float length, float stretch, Vector3 toward,
        float alpha, int phase)
    {
        Vector3 up = lean * Vector3.up, right = lean * Vector3.right;
        for (int i = 0; i < tongues.Length; i++)
        {
            float side = (i & 1) == 0 ? 1f : -1f;
            float cycle = Time.time * (2.1f + .23f * i) + (i + phase) * .37f;
            float life = cycle - Mathf.Floor(cycle);
            float waver = Mathf.Sin(Time.time * 11f + i + phase) * .012f;
            var tongue = tongues[i];
            tongue.enabled = true;
            tongue.transform.position = point + up * (length * (.1f + .26f * life))
                + right * (length * stretch * (side * (.042f + .03f * life) + waver)) + toward;
            tongue.transform.rotation = lean * Quaternion.Euler(0, 0, -side * 22f * life);
            float wide = length * .15f * (1f - .55f * life) / tongue.sprite.bounds.size.x;
            tongue.transform.localScale = new Vector3(wide, wide * 1.8f, wide);
            tongue.color = new Color(.3f + .5f * (1f - life), 1f, .55f + .3f * (1f - life), Mathf.Sin(life * Mathf.PI) * alpha);
        }
    }

    private static void Draw(Strike strike, Quaternion facing, Vector3 flat)
    {
        float age = Time.time - strike.Start;
        if (age >= Fall + Hold + Fade) { Hide(strike); return; }
        // It holds on to the enemy for as long as there is one.
        if (!strike.Enemy.IsNullOrDestroyed()) strike.Foot = strike.Enemy.position();
        float fade = age <= Fall + Hold ? 1f : 1f - (age - Fall - Hold) / Fade;
        float drop = Mathf.Clamp01(age / Fall);
        float height = DropHeight * (1f - drop * drop * drop);
        float since = age - Fall;
        // Struck into the ground, it quivers about its point and settles.
        float quiver = since > 0f ? Mathf.Sin(since * 55f) * 5f * Mathf.Exp(-since * 9f) : 0f;
        var point = strike.Foot + Vector3.down * Sunk - flat * TowardCamera + Vector3.up * height;
        // Upright in the world and only turned round to the camera, so that it comes straight down.
        var upright = Quaternion.LookRotation(flat) * Quaternion.Euler(0, 0, quiver);
        var centre = point + upright * Vector3.up * (Length * .5f);
        float scale = Length / strike.Pin.sprite.bounds.size.y;
        float beat = .5f + .5f * Mathf.Sin(age * 18f);

        strike.Pin.transform.position = centre;
        strike.Pin.transform.rotation = upright;
        strike.Pin.transform.localScale = new Vector3(scale * 1.25f, scale, scale);
        strike.Pin.color = new Color(1f, 1f, 1f, fade);
        strike.Aura.transform.position = centre + flat * .02f;
        strike.Aura.transform.rotation = upright;
        strike.Aura.transform.localScale = new Vector3(scale * (2f + .35f * beat), scale * 1.05f, scale);
        strike.Aura.color = new Color(Soul.r, Soul.g, Soul.b, (.3f + .25f * beat) * fade);
        strike.Trail.transform.position = point + Vector3.up * (Length * .6f);
        strike.Trail.emitting = age < Fall;

        Lick(strike.Licks, point, upright, Length, 1.25f, -flat * .05f, fade, 0);

        // A mark closes on the spot while the pin is still in the air.
        strike.Mark.enabled = age < Fall;
        if (strike.Mark.enabled)
        {
            strike.Mark.transform.position = strike.Foot + Vector3.up * .1f;
            strike.Mark.transform.rotation = Quaternion.Euler(90, age * 400f, 0);
            GasparSprites.SetWidth(strike.Mark, Mathf.Lerp(3.6f, 1f, drop));
            strike.Mark.color = new Color(Soul.r, Soul.g, Soul.b, .5f * drop);
        }

        bool landed = since >= 0f;
        strike.Ground.enabled = strike.Flash.enabled = strike.Ring.enabled = landed;
        if (!landed) return;
        if (!strike.Landed)
        {
            strike.Landed = true;
            strike.Shards.transform.position = strike.Foot + Vector3.up * .3f;
            strike.Shards.Play();
            strike.Flames.Play();
        }
        // The shards are thrown once; the fire burns for as long as the pin stands.
        if (since > .08f && strike.Shards.isEmitting) strike.Shards.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        if (since > Hold && strike.Flames.isEmitting) strike.Flames.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        strike.Flames.transform.position = strike.Foot + Vector3.up * .15f - flat * TowardCamera;

        float wave = Mathf.Clamp01(since / .4f);
        strike.Ring.enabled = wave < 1f;
        strike.Ring.transform.position = strike.Foot + Vector3.up * .14f;
        strike.Ring.transform.rotation = Quaternion.Euler(90, 0, 0);
        GasparSprites.SetWidth(strike.Ring, Mathf.Lerp(.8f, 4.6f, 1f - (1f - wave) * (1f - wave)));
        strike.Ring.color = new Color(1f, 1f, 1f, (1f - wave) * (1f - wave));
        strike.Ground.transform.position = strike.Foot + Vector3.up * .08f;
        strike.Ground.transform.rotation = Quaternion.Euler(90, 0, 0);
        GasparSprites.SetWidth(strike.Ground, 2.2f + .2f * beat);
        strike.Ground.color = new Color(Soul.r, Soul.g, Soul.b, (.45f + .2f * beat) * fade);
        float flash = Mathf.Clamp01(since / .18f);
        strike.Flash.enabled = flash < 1f;
        strike.Flash.transform.position = strike.Foot + Vector3.up * .6f - flat * (TowardCamera + .1f);
        strike.Flash.transform.rotation = facing;
        GasparSprites.SetWidth(strike.Flash, Mathf.Lerp(1.4f, 3f, flash));
        strike.Flash.color = new Color(.8f, 1f, .9f, 1f - flash);
    }

    private static void Create()
    {
        pinSprite = OrbArt.Named("uhkeiros_pin");
        burstSprite = OrbArt.Named("uhkeiros_burst");
        var puff = OrbArt.Named("rahyeh_flamepuff");
        if (pinSprite == null || burstSprite == null || puff == null)
            throw new InvalidOperationException("The Soulpin strike art is missing.");
        glowSprite = GasparSprites.Glow();
        puffSprite = puff;
        material = GasparSprites.Material(false);
        additive = GasparSprites.Material(true);
        streak = GasparSprites.Material(true);
        streak.mainTexture = Texture2D.whiteTexture;
        flame = GasparSprites.Material(true);
        flame.mainTexture = puff.texture;
        spark = GasparSprites.Material(true);
        spark.mainTexture = glowSprite.texture;
        root = new GameObject("Uhkeiros_SoulpinStrikes") { hideFlags = HideFlags.HideAndDontSave };
    }

    // Made as they are first needed, so that the first burst does not build the whole pool at once.
    private static Strike Make()
    {
        var holder = new GameObject("Soulpin");
        holder.transform.SetParent(root.transform, false);
        var parent = holder.transform;
        var strike = new Strike
        {
            Root = holder,
            Pin = GasparSprites.Create("Pin", parent, pinSprite, material, 5),
            Aura = GasparSprites.Create("Aura", parent, pinSprite, additive, 4),
            Ring = GasparSprites.Create("Ring", parent, burstSprite, additive, 2),
            Mark = GasparSprites.Create("Mark", parent, burstSprite, additive, 1),
            Ground = GasparSprites.Create("Ground", parent, glowSprite, additive, 1),
            Flash = GasparSprites.Create("Flash", parent, glowSprite, additive, 7),
        };
        var trail = new GameObject("Trail");
        trail.transform.SetParent(parent, false);
        strike.Trail = trail.AddComponent<TrailRenderer>();
        strike.Trail.sharedMaterial = streak;
        strike.Trail.time = .2f;
        strike.Trail.minVertexDistance = .05f;
        strike.Trail.startWidth = .75f;
        strike.Trail.endWidth = 0f;
        strike.Trail.shadowCastingMode = ShadowCastingMode.Off;
        strike.Trail.receiveShadows = false;
        strike.Trail.sortingOrder = 3;
        strike.Trail.colorGradient = Gradient(new Color(.8f, 1f, .9f), new Color(.1f, .8f, .35f));
        strike.Trail.emitting = false;
        strike.Licks = Flames(parent, 6);

        strike.Shards = Emitter(parent, "Shards", spark, 6);
        var main = strike.Shards.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(.35f, .8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 7f);
        main.startSize = new ParticleSystem.MinMaxCurve(.1f, .26f);
        main.startColor = new ParticleSystem.MinMaxGradient(Soul, new Color(.85f, 1f, .9f, 1f));
        main.gravityModifier = new ParticleSystem.MinMaxCurve(1.1f);
        main.maxParticles = 40;
        var emission = strike.Shards.emission;
        emission.rateOverTime = new ParticleSystem.MinMaxCurve(420f);
        var shape = strike.Shards.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = .25f;

        strike.Flames = Emitter(parent, "Flames", flame, 6);
        var burning = strike.Flames.main;
        burning.startLifetime = new ParticleSystem.MinMaxCurve(.35f, .65f);
        burning.startSpeed = new ParticleSystem.MinMaxCurve(.05f, .2f);
        burning.startSize = new ParticleSystem.MinMaxCurve(.45f, .85f);
        burning.startRotation = new ParticleSystem.MinMaxCurve(-.3f, .3f);
        burning.startColor = new ParticleSystem.MinMaxGradient(new Color(.15f, .9f, .4f, .9f), new Color(.6f, 1f, .75f, .9f));
        burning.gravityModifier = new ParticleSystem.MinMaxCurve(-.25f);
        burning.maxParticles = 30;
        var rate = strike.Flames.emission;
        rate.rateOverTime = new ParticleSystem.MinMaxCurve(34f);
        var around = strike.Flames.shape;
        around.shapeType = ParticleSystemShapeType.Sphere;
        around.radius = .45f;
        return strike;
    }

    internal static ParticleSystem Emitter(Transform parent, string name, Material drawnWith, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var system = go.AddComponent<ParticleSystem>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = system.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var colour = system.colorOverLifetime;
        colour.enabled = true;
        colour.color = new ParticleSystem.MinMaxGradient(Gradient(Color.white, new Color(.4f, .9f, .6f)));
        var shrink = system.sizeOverLifetime;
        shrink.enabled = true;
        shrink.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1f, 1, .2f));
        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = drawnWith;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.sortingOrder = order;
        return system;
    }

    internal static Gradient Gradient(Color start, Color end)
    {
        var gradient = new Gradient();
        gradient.SetKeys(new Il2CppStructArray<GradientColorKey>(new[] { new GradientColorKey(start, 0), new GradientColorKey(end, 1) }),
            new Il2CppStructArray<GradientAlphaKey>(new[]
            {
                new GradientAlphaKey(1, 0), new GradientAlphaKey(.75f, .5f), new GradientAlphaKey(0, 1),
            }));
        return gradient;
    }

    private static void Spawn(Actor enemy)
    {
        int chosen = -1;
        for (int i = 0; i < PoolSize; i++)
        {
            if (pool[i] == null || !pool[i].Active) { chosen = i; break; }
            if (chosen < 0 || pool[i].Start < pool[chosen].Start) chosen = i;
        }
        var strike = pool[chosen] ??= Make();
        strike.Enemy = enemy;
        strike.Foot = enemy.position();
        strike.Start = Time.time;
        strike.Active = true;
        strike.Landed = false;
        strike.Root.SetActive(true);
    }

    private static void Hide(Strike strike)
    {
        strike.Active = false;
        strike.Enemy = null;
        strike.Root.SetActive(false);
    }

    internal static void Clear()
    {
        if (root != null) Object.Destroy(root);
        foreach (var used in new[] { material, additive, streak, flame, spark })
            if (used != null) Object.Destroy(used);
        if (glowSprite != null)
        {
            Object.Destroy(glowSprite.texture);
            Object.Destroy(glowSprite);
        }
        root = null;
        material = additive = streak = flame = spark = null;
        glowSprite = null;
        for (int i = 0; i < pool.Length; i++) pool[i] = null;
        // OrbArt owns the cached generated textures.
    }
}
