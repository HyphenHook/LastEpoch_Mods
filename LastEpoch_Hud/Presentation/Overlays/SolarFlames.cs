using System;
using System.Collections.Generic;
using Il2Cpp;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using LastEpoch_Hud.Scripts;
using LastEpoch_Hud.Scripts.Mods.Items.Crafting;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace LastEpoch_Hud.Presentation.Overlays;

/// <summary>
/// The golden fire on a combusting enemy: a copy of the game’s own Ignite effect turned gold, with solar touches around
/// it (a sun ring turning under the enemy, a glow, and sparks rising). If the game’s effect cannot be had, flames of the
/// mod’s own stand in.
/// </summary>
internal static class SolarFlames
{
    private const int MostEnemies = 8;

    private sealed class Fire
    {
        internal GameObject Root;
        internal ParticleSystem[] Systems;
        internal GameObject Ignite;
        internal AilmentVFX Script;
        internal SpriteRenderer Ring, Glow;
        internal float Width;
        internal float EndedAt = -1f;
    }

    private static readonly Dictionary<IntPtr, Fire> fires = new();
    private static readonly HashSet<IntPtr> seen = new();
    private static readonly List<IntPtr> gone = new();
    private static Material body, core, sparks;
    private static Sprite dot;
    private static Sprite ringSprite;
    private static readonly Dictionary<int, Texture2D> whitened = new();
    // One golden copy of each of the effect’s materials, shared by every enemy, so they draw together.
    private static readonly Dictionary<int, Material> golden = new();
    private static bool failed, logged, copyFailed;
    private static readonly Color Gold = new(1f, .84f, .22f, 1f), PaleGold = new(1f, .96f, .62f, 1f);

    internal static void Show(List<Actor> burning)
    {
        if (failed) return;
        seen.Clear();
        try
        {
            foreach (var enemy in burning)
            {
                if (enemy.IsNullOrDestroyed()) continue;
                var key = enemy.Pointer;
                if (!fires.TryGetValue(key, out var fire) || fire.Root == null)
                {
                    if (fires.Count >= MostEnemies) continue;
                    fires[key] = fire = Make(enemy);
                }
                seen.Add(key);
                if (fire.EndedAt >= 0f)
                {
                    fire.EndedAt = -1f;
                    if (fire.Script != null) fire.Script.enabled = true;
                    foreach (var system in fire.Systems)
                        if (system != null) system.Play();
                    if (fire.Ring != null) fire.Ring.enabled = fire.Glow.enabled = true;
                }
                fire.Root.transform.position = enemy.position() + Vector3.up * (fire.Root.transform.localScale.y * .55f);
                Dress(fire, enemy.position());
            }
            gone.Clear();
            foreach (var pair in fires)
            {
                if (seen.Contains(pair.Key)) continue;
                var fire = pair.Value;
                if (fire.Root == null) { gone.Add(pair.Key); continue; }
                // The flames already in the air burn out before the set is removed.
                if (fire.EndedAt < 0f)
                {
                    fire.EndedAt = Time.time;
                    // The effect’s own script would keep feeding the flames.
                    if (fire.Script != null) fire.Script.enabled = false;
                    foreach (var system in fire.Systems)
                        if (system != null) system.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                    if (fire.Ring != null) fire.Ring.enabled = fire.Glow.enabled = false;
                }
                else if (Time.time - fire.EndedAt > 1.2f)
                {
                    Remove(fire);
                    gone.Add(pair.Key);
                }
            }
            foreach (var key in gone) fires.Remove(key);
        }
        catch (Exception ex)
        {
            failed = true;
            Clear();
            Main.logger_instance?.Warning("Solar Combustion flames: " + ex.Message);
        }
    }

    private static Fire Make(Actor enemy)
    {
        Prepare();
        float height = 1.7f, width = .9f;
        bool any = false;
        var bounds = new Bounds();
        foreach (var renderer in enemy.gameObject.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (renderer == null || !renderer.enabled) continue;
            if (!any) bounds = renderer.bounds;
            else bounds.Encapsulate(renderer.bounds);
            any = true;
        }
        if (any)
        {
            height = Mathf.Clamp(bounds.size.y, .9f, 3.4f);
            width = Mathf.Clamp(Mathf.Min(bounds.size.x, bounds.size.z), .6f, 2.2f);
        }
        float size = Mathf.Clamp((height + width) * .3f, .5f, 1.5f);
        var root = new GameObject("Solar_Combustion_Fire") { hideFlags = HideFlags.HideAndDontSave };
        // The emitters are spheres stretched to the enemy by this scale; it does not stretch the flames themselves.
        root.transform.localScale = new Vector3(width, height, width);
        root.transform.position = enemy.position() + Vector3.up * (height * .55f);
        var fire = new Fire { Root = root, Width = width };
        var systems = new List<ParticleSystem>();
        fire.Ignite = GoldenIgnite(enemy, fire, systems);
        if (fire.Ignite == null)
        {
            systems.Add(Flame(root.transform, "Body", body, size * .85f, 34f, .5f, .9f, .42f,
                new Color(1f, .62f, .08f, .85f), new Color(1f, .82f, .2f, .95f), -.22f, 4));
            systems.Add(Flame(root.transform, "Core", core, size * .55f, 26f, .35f, .65f, .3f,
                new Color(1f, .86f, .35f, .85f), new Color(1f, .97f, .75f, 1f), -.3f, 5));
        }
        systems.Add(Sparks(root.transform, size));
        fire.Systems = systems.ToArray();
        // Kept out of the stretched root, so they stay round.
        fire.Ring = GasparSprites.Create("Solar_Ring", null, ringSprite, core, 1);
        fire.Glow = GasparSprites.Create("Solar_Glow", null, dot, core, 2);
        fire.Ring.gameObject.hideFlags = fire.Glow.gameObject.hideFlags = HideFlags.HideAndDontSave;
        Dress(fire, enemy.position());
        if (!logged)
        {
            logged = true;
            Main.logger_instance?.Msg("Solar Combustion flames: on " + enemy.gameObject.name + ", height " + height + ", width "
                + width + ", shader " + body.shader.name + ".");
        }
        return fire;
    }

    // The sun ring turning on the ground and the glow about the body.
    private static void Dress(Fire fire, Vector3 feet)
    {
        if (fire.Ring == null) return;
        var camera = Camera.main;
        float beat = .5f + .5f * Mathf.Sin(Time.time * 6f);
        fire.Ring.transform.position = feet + Vector3.up * .1f;
        fire.Ring.transform.rotation = Quaternion.Euler(90, Time.time * 70f, 0);
        GasparSprites.SetWidth(fire.Ring, fire.Width * 2.3f);
        fire.Ring.color = new Color(1f, .8f, .2f, .75f + .2f * beat);
        fire.Glow.transform.position = feet + Vector3.up * (fire.Root.transform.localScale.y * .55f);
        if (camera != null) fire.Glow.transform.rotation = camera.transform.rotation;
        GasparSprites.SetWidth(fire.Glow, fire.Width * 2.1f);
        fire.Glow.color = new Color(1f, .7f, .1f, .22f + .12f * beat);
    }

    // The game’s own Ignite fire, borrowed from its pool long enough to copy, and the copy turned gold. The borrowed one
    // goes back untouched, so real Ignites keep their colour.
    private static GameObject GoldenIgnite(Actor enemy, Fire fire, List<ParticleSystem> into)
    {
        if (copyFailed) return null;
        try
        {
            var pool = AilmentVFXPool.instance;
            if (pool.IsNullOrDestroyed()) return null;
            var borrowed = pool.GetAilmentVFX(AilmentID.Ignite, Ailment.VFXType.Main);
            if (borrowed.IsNullOrDestroyed()) return null;
            var place = borrowed.positionOnActor;
            var copy = Object.Instantiate(borrowed.gameObject);
            pool.poolVFX(borrowed, Ailment.VFXType.Main);
            copy.name = "Solar_Ignite";
            copy.hideFlags = HideFlags.HideAndDontSave;
            copy.SetActive(true);
            var own = copy.GetComponent<AilmentVFX>();
            if (!own.IsNullOrDestroyed())
            {
                // The script stays, as it may be what feeds the flames; it must not hand this copy to the game’s pool.
                own.autoPoolAfterDuration = false;
                own.setCount(3f);
                fire.Script = own;
            }
            var creator = enemy.gameObject.GetComponentInChildren<AilmentVFXCreator>();
            var parent = creator.IsNullOrDestroyed() || place == ParticleParent.None ? null : creator.GetVFXParentTransform(place);
            if (parent.IsNullOrDestroyed()) parent = enemy.transform;
            copy.transform.SetParent(parent, false);
            copy.transform.localPosition = Vector3.zero;
            foreach (var system in copy.GetComponentsInChildren<ParticleSystem>(true))
            {
                Gild(system);
                into.Add(system);
                system.Play();
            }
            foreach (var renderer in copy.GetComponentsInChildren<Renderer>(true)) Gild(renderer);
            foreach (var light in copy.GetComponentsInChildren<Light>(true)) light.color = Gold;
            if (!logged)
                Main.logger_instance?.Msg("Solar Combustion: copied the game’s Ignite effect (" + into.Count + " particle systems, placed "
                    + place + ").");
            return copy;
        }
        catch (Exception ex)
        {
            copyFailed = true;
            Main.logger_instance?.Warning("Solar Combustion, copying the Ignite effect: " + ex.Message);
            return null;
        }
    }

    private static void Gild(ParticleSystem system)
    {
        var main = system.main;
        main.startColor = new ParticleSystem.MinMaxGradient(Gold, PaleGold);
        var over = system.colorOverLifetime;
        over.enabled = true;
        over.color = new ParticleSystem.MinMaxGradient(Fade(Color.white, new Color(1f, .9f, .5f), new Color(1f, .6f, .05f)));
    }

    // Its own copy of each material, its picture drained of colour so that the gold tint is all the colour there is.
    private static void Gild(Renderer renderer)
    {
        var originals = renderer.sharedMaterials;
        if (originals == null || originals.Length == 0) return;
        var replaced = new Il2CppReferenceArray<Material>(originals.Length);
        for (int i = 0; i < originals.Length; i++)
        {
            var original = originals[i];
            if (original == null) continue;
            int key = original.GetInstanceID();
            if (golden.TryGetValue(key, out var made) && made != null)
            {
                replaced[i] = made;
                continue;
            }
            var material = new Material(original) { hideFlags = HideFlags.HideAndDontSave };
            var picture = material.HasProperty("_MainTex") ? material.mainTexture : null;
            var white = Whiten(picture);
            if (white != null) material.mainTexture = white;
            foreach (string property in new[] { "_TintColor", "_Color", "_BaseColor", "_EmissionColor" })
                if (material.HasProperty(property))
                {
                    var had = material.GetColor(property);
                    // Keep how bright and how solid it was; only the hue becomes gold.
                    float bright = Mathf.Max(had.r, Mathf.Max(had.g, had.b));
                    material.SetColor(property, new Color(bright, bright * .8f, bright * .18f, had.a));
                }
            if (!logged)
                Main.logger_instance?.Msg("Solar Combustion Ignite layer " + renderer.name + ": shader " + material.shader.name
                    + ", picture " + (picture == null ? "none" : picture.name) + (white != null ? " (whitened)" : "") + ".");
            golden[key] = material;
            replaced[i] = material;
        }
        renderer.sharedMaterials = replaced;
    }

    private static Texture2D Whiten(Texture picture)
    {
        if (picture == null) return null;
        int key = picture.GetInstanceID();
        if (whitened.TryGetValue(key, out var made)) return made;
        whitened[key] = null;
        try
        {
            int width = Mathf.Min(picture.width, 1024), height = Mathf.Min(picture.height, 1024);
            var target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            var active = RenderTexture.active;
            Graphics.Blit(picture, target);
            RenderTexture.active = target;
            var copy = new Texture2D(width, height, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            copy.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(target);
            var pixels = copy.GetPixels32();
            for (int i = 0; i < pixels.Length; i++)
            {
                var pixel = pixels[i];
                byte value = pixel.r > pixel.g ? pixel.r : pixel.g;
                if (pixel.b > value) value = pixel.b;
                pixels[i] = new Color32(value, value, value, pixel.a);
            }
            copy.SetPixels32(pixels);
            copy.wrapMode = picture.wrapMode;
            copy.Apply();
            whitened[key] = copy;
            return copy;
        }
        catch (Exception ex)
        {
            Main.logger_instance?.Warning("Solar Combustion, whitening " + picture.name + ": " + ex.Message);
            return null;
        }
    }

    private static void Remove(Fire fire)
    {
        if (fire.Ignite != null) Object.Destroy(fire.Ignite);
        if (fire.Ring != null) Object.Destroy(fire.Ring.gameObject);
        if (fire.Glow != null) Object.Destroy(fire.Glow.gameObject);
        if (fire.Root != null) Object.Destroy(fire.Root);
    }

    private static ParticleSystem Emitter(Transform parent, string name, Material material, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var system = go.AddComponent<ParticleSystem>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.sortingOrder = order;
        return system;
    }

    private static ParticleSystem Flame(Transform parent, string name, Material material, float size, float rate, float shortest,
        float longest, float radius, Color from, Color to, float rise, int order)
    {
        var system = Emitter(parent, name, material, order);
        var main = system.main;
        main.loop = true;
        main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(shortest, longest);
        main.startSpeed = new ParticleSystem.MinMaxCurve(.02f, .12f);
        main.startSize = new ParticleSystem.MinMaxCurve(size * .6f, size);
        // Nearly upright, so that the flames point up.
        main.startRotation = new ParticleSystem.MinMaxCurve(-.35f, .35f);
        main.startColor = new ParticleSystem.MinMaxGradient(from, to);
        main.gravityModifier = new ParticleSystem.MinMaxCurve(rise);
        main.maxParticles = 48;
        main.scalingMode = ParticleSystemScalingMode.Shape;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = system.emission;
        emission.rateOverTime = new ParticleSystem.MinMaxCurve(rate);
        var shape = system.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = radius;
        var noise = system.noise;
        noise.enabled = true;
        noise.strength = new ParticleSystem.MinMaxCurve(.14f);
        noise.frequency = 1.4f;
        var colour = system.colorOverLifetime;
        colour.enabled = true;
        colour.color = new ParticleSystem.MinMaxGradient(Fade(Color.white, new Color(1f, .85f, .55f), new Color(1f, .35f, .05f)));
        var shrink = system.sizeOverLifetime;
        shrink.enabled = true;
        shrink.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1f, 1, .25f));
        system.Play();
        return system;
    }

    private static ParticleSystem Sparks(Transform parent, float size)
    {
        var system = Emitter(parent, "Sparks", sparks, 6);
        var main = system.main;
        main.loop = true;
        main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(.6f, 1.1f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(.2f, .7f);
        main.startSize = new ParticleSystem.MinMaxCurve(size * .05f, size * .11f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, .7f, .1f, 1f), new Color(1f, .95f, .6f, 1f));
        main.gravityModifier = new ParticleSystem.MinMaxCurve(-.18f);
        main.maxParticles = 16;
        main.scalingMode = ParticleSystemScalingMode.Shape;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = system.emission;
        emission.rateOverTime = new ParticleSystem.MinMaxCurve(9f);
        var shape = system.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = .45f;
        var noise = system.noise;
        noise.enabled = true;
        noise.strength = new ParticleSystem.MinMaxCurve(.45f);
        noise.frequency = .9f;
        var colour = system.colorOverLifetime;
        colour.enabled = true;
        colour.color = new ParticleSystem.MinMaxGradient(Fade(Color.white, new Color(1f, .8f, .3f), new Color(1f, .4f, 0f)));
        system.Play();
        return system;
    }

    private static Gradient Fade(Color start, Color middle, Color end)
    {
        var fade = new Gradient();
        fade.SetKeys(new Il2CppStructArray<GradientColorKey>(new[]
        {
            new GradientColorKey(start, 0), new GradientColorKey(middle, .45f), new GradientColorKey(end, 1),
        }), new Il2CppStructArray<GradientAlphaKey>(new[]
        {
            new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .15f), new GradientAlphaKey(.75f, .6f), new GradientAlphaKey(0, 1),
        }));
        return fade;
    }

    private static void Prepare()
    {
        var puff = OrbArt.Named("rahyeh_flamepuff");
        if (puff == null) throw new InvalidOperationException("The flame texture is missing.");
        if (dot == null) dot = GasparSprites.Glow();
        ringSprite = OrbArt.Named("rahyeh_flare");
        if (ringSprite == null) throw new InvalidOperationException("The solar ring art is missing.");
        // The body is painted solid, so it reads on bright ground; the core and sparks add light.
        if (body == null)
        {
            body = GasparSprites.Material(false);
            body.mainTexture = puff.texture;
        }
        if (core == null)
        {
            core = GasparSprites.Material(true);
            core.mainTexture = puff.texture;
        }
        if (sparks == null)
        {
            sparks = GasparSprites.Material(true);
            sparks.mainTexture = dot.texture;
        }
    }

    internal static void Clear()
    {
        foreach (var fire in fires.Values) Remove(fire);
        fires.Clear();
        foreach (var texture in whitened.Values)
            if (texture != null) Object.Destroy(texture);
        whitened.Clear();
        foreach (var material in golden.Values)
            if (material != null) Object.Destroy(material);
        golden.Clear();
        if (body != null) Object.Destroy(body);
        if (core != null) Object.Destroy(core);
        if (sparks != null) Object.Destroy(sparks);
        if (dot != null)
        {
            Object.Destroy(dot.texture);
            Object.Destroy(dot);
        }
        body = core = sparks = null;
        dot = null;
    }
}
