using System;
using Il2Cpp;
using LastEpoch_Hud.Scripts;
using LastEpoch_Hud.Scripts.Core.Uhkeiros;
using LastEpoch_Hud.Scripts.Mods.Character.Uhkeiros;
using LastEpoch_Hud.Scripts.Mods.Items.Jewels;
using LastEpoch_Hud.Scripts.Mods.Items.Crafting;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace LastEpoch_Hud.Presentation.Overlays;

/// <summary>
/// The effects of Fossilized Marrow of Uhkeiros. Harvest also cuts a soul slash across what you hit. Blight: a ring of necrotic rot lies about your feet, grave fire
/// running round it. Harvest: small necrotic souls flow round you, trailing light. Undeath: when it is put on, small
/// dragon bones, solid ones, push up out of the ground around you and shatter, and their pieces fly up and circle you
/// from then on, in a green mist.
/// </summary>
internal static class UhkeirosAuraEffects
{
    private const int Souls = 5, Bones = 3, Pieces = DragonBoneShape.Pieces;
    private const float CircleWidth = 2.4f, RingRadius = .95f;
    // A bone is up at Rising and shatters at Shatter; its pieces reach you at Gathered and circle from then on.
    // Putting the Marrow on raises the bones. TakenOff is longer than the frame or two it takes to read the equipment.
    private const float Rising = .55f, Shatter = 1.05f, Gathered = 1.95f, TakenOff = .2f;
    private static readonly Color Soul = new(.35f, 1f, .6f, 1f);
    private const int SlashPool = 24;
    private const float SlashLife = .24f, SlashHeight = 1f, SlashTowardCamera = .6f;

    private struct Cut
    {
        internal SpriteRenderer Art;
        internal Vector3 At;
        internal float Start, Turn;
    }

    private static readonly Cut[] slashes = new Cut[SlashPool];
    private static int nextSlash;
    private static Sprite slashSprite;

    private sealed class Wisp
    {
        internal SpriteRenderer Art, Glow;
        internal TrailRenderer Trail;
        internal ParticleSystem Fire;
    }

    private sealed class Chunk
    {
        internal GameObject Go;
        internal Mesh Mesh;
        internal DragonBoneShape.Piece Shape;
        internal TrailRenderer Trail;
    }

    private sealed class Bone
    {
        internal DragonBoneShape Shape;
        internal readonly Chunk[] Chunks = new Chunk[Pieces];
        internal SpriteRenderer Glow, Flash;
        internal ParticleSystem Dust, Splinters;
        internal Vector3 Foot;
        internal Quaternion Turn;
        internal float Size, Start = -100f;
    }

    private static readonly Bone[] bones = new Bone[Bones];
    private static Material boneMaterial;
    private static readonly Wisp[] souls = new Wisp[Souls];
    private static readonly ParticleSystem[] rim = new ParticleSystem[3];
    private static ParticleSystem mist, motes;
    private static SpriteRenderer circle, circleGlow;
    private static Sprite circleSprite, soulSprite, glowSprite;
    private static Material material, additive, streak, flame, spark;
    private static GameObject root;
    private static bool unavailable;
    private static float blightShown, harvestShown, undeathShown, bareSince = -1f;

    // True once the bones have risen and broken, so that a new area shows the pieces already circling. It starts true:
    // entering the game with the Marrow already on is not putting it on.
    private static bool formed = true;

    internal static void Tick()
    {
        if (!Scenes.IsGameScene()) { Clear(); return; }
        var camera = Camera.main;
        var player = Refs_Manager.player_actor;
        bool alive = !player.IsNullOrDestroyed() && !player.health.IsNullOrDestroyed() && player.health.currentHealth > 0;
        bool blight = alive && UhkeirosBuffs.IsActive(player, UhkeirosBuffKind.Blight);
        bool harvest = alive && UhkeirosBuffs.IsActive(player, UhkeirosBuffKind.Harvest);
        bool undeath = alive && UhkeirosBuffs.IsActive(player, UhkeirosBuffKind.Undeath);
        if (alive)
        {
            if ((UhkeirosMarrow.EquippedMask & (1 << (int)UhkeirosBuffKind.Undeath)) == 0)
            {
                if (bareSince < 0f) bareSince = Time.time;
            }
            else
            {
                // Just put on: the bones rise from the ground again.
                if (bareSince >= 0f && Time.time - bareSince > TakenOff)
                {
                    formed = false;
                    foreach (var bone in bones)
                        if (bone != null) Put(bone);
                }
                bareSince = -1f;
            }
        }
        if (unavailable || camera == null || !alive) { UhkeirosCombat.SoulSlashes.Clear(); Hide(); return; }
        try
        {
            if (root == null)
            {
                if (!blight && !harvest && !undeath) { UhkeirosCombat.SoulSlashes.Clear(); return; }
                Create();
            }
            var feet = player.position();
            var facing = camera.transform.rotation;
            var flat = camera.transform.forward;
            flat.y = 0f;
            flat = flat.sqrMagnitude > .01f ? flat.normalized : Vector3.forward;
            blightShown = Mathf.MoveTowards(blightShown, blight ? 1f : 0f, Time.deltaTime * 2.5f);
            harvestShown = Mathf.MoveTowards(harvestShown, harvest ? 1f : 0f, Time.deltaTime * 2.5f);
            undeathShown = Mathf.MoveTowards(undeathShown, undeath ? 1f : 0f, Time.deltaTime * 2.5f);
            DrawBlight(feet);
            DrawHarvest(feet, facing, flat);
            DrawUndeath(feet, facing);
            DrawSlashes(facing, camera.transform.forward);
        }
        catch (Exception ex)
        {
            unavailable = true;
            Clear();
            Main.logger_instance?.Warning("Uhkeiros effects: " + ex.Message);
        }
    }

    // Each hit is cut through at an angle of its own; the cut lengthens and is gone.
    private static void DrawSlashes(Quaternion facing, Vector3 forward)
    {
        foreach (var at in UhkeirosCombat.SoulSlashes)
        {
            ref var fresh = ref slashes[nextSlash];
            nextSlash = (nextSlash + 1) % SlashPool;
            fresh.At = at + Vector3.up * SlashHeight;
            fresh.Start = Time.time;
            fresh.Turn = UnityEngine.Random.Range(-70f, 70f);
        }
        UhkeirosCombat.SoulSlashes.Clear();
        for (int i = 0; i < SlashPool; i++)
        {
            var cut = slashes[i];
            float t = (Time.time - cut.Start) / SlashLife;
            cut.Art.enabled = cut.Start > 0f && t < 1f;
            if (!cut.Art.enabled) continue;
            cut.Art.transform.position = cut.At - forward * SlashTowardCamera;
            cut.Art.transform.rotation = facing * Quaternion.Euler(0, 0, cut.Turn);
            GasparSprites.SetWidth(cut.Art, Mathf.Lerp(1.7f, 2.7f, Mathf.Sqrt(t)));
            cut.Art.color = new Color(1f, 1f, 1f, 1f - t * t);
        }
    }

    private static void Keep(ParticleSystem system, bool on)
    {
        if (on && !system.isEmitting) system.Play();
        else if (!on && system.isEmitting) system.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    // The ring of rot lies flat under the character and turns slowly; fire runs round its ring.
    private static void DrawBlight(Vector3 feet)
    {
        bool on = blightShown > 0f;
        circle.enabled = circleGlow.enabled = on;
        for (int i = 0; i < rim.Length; i++)
        {
            float angle = Time.time * 2.6f + i * Mathf.PI * 2f / rim.Length;
            rim[i].transform.position = feet + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * RingRadius + Vector3.up * .15f;
            Keep(rim[i], blightShown >= 1f);
        }
        if (!on) return;
        float beat = .5f + .5f * Mathf.Sin(Time.time * 3f);
        float grow = Mathf.Lerp(.5f, 1f, blightShown);
        circle.transform.position = feet + Vector3.up * .08f;
        circle.transform.rotation = Quaternion.Euler(90, Time.time * 14f, 0);
        GasparSprites.SetWidth(circle, CircleWidth * grow);
        circle.color = new Color(1f, 1f, 1f, .95f * blightShown);
        circleGlow.transform.position = feet + Vector3.up * .05f;
        circleGlow.transform.rotation = Quaternion.Euler(90, 0, 0);
        GasparSprites.SetWidth(circleGlow, CircleWidth * 1.15f * grow);
        circleGlow.color = new Color(.2f, 1f, .45f, (.28f + .18f * beat) * blightShown);
    }

    // Each soul keeps its own pace, width of path and height, and every other one goes the other way.
    private static void DrawHarvest(Vector3 feet, Quaternion facing, Vector3 flat)
    {
        bool on = harvestShown > 0f;
        for (int i = 0; i < Souls; i++)
        {
            var soul = souls[i];
            soul.Art.enabled = soul.Glow.enabled = on;
            float way = (i & 1) == 0 ? 1f : -1f;
            float angle = way * Time.time * (1.7f + .22f * i) + i * Mathf.PI * 2f / Souls;
            float reach = .8f + .28f * Mathf.Sin(Time.time * 1.6f + i * 2.1f);
            float height = 1.1f + .55f * Mathf.Sin(Time.time * (1.2f + .17f * i) + i * 1.7f);
            var at = feet + new Vector3(Mathf.Cos(angle) * reach, height, Mathf.Sin(angle) * reach);
            soul.Trail.transform.position = at;
            soul.Trail.emitting = harvestShown >= 1f;
            soul.Fire.transform.position = at;
            Keep(soul.Fire, harvestShown >= 1f);
            if (!on) continue;
            float beat = .5f + .5f * Mathf.Sin(Time.time * 7f + i);
            soul.Art.transform.position = at;
            soul.Art.transform.rotation = facing * Quaternion.Euler(0, 0, Mathf.Sin(Time.time * 3f + i) * 12f);
            GasparSprites.SetWidth(soul.Art, .48f);
            soul.Art.color = new Color(1f, 1f, 1f, harvestShown);
            soul.Glow.transform.position = at + flat * .05f;
            soul.Glow.transform.rotation = facing;
            GasparSprites.SetWidth(soul.Glow, .42f + .08f * beat);
            soul.Glow.color = new Color(Soul.r, Soul.g, Soul.b, (.35f + .2f * beat) * harvestShown);
        }
    }

    // Worn: shards of dragon bone ride slowly round the waist and ribs, over a low green mist, with motes rising.
    private static void DrawUndeath(Vector3 feet, Quaternion facing)
    {
        bool on = undeathShown > 0f;
        mist.transform.position = feet + Vector3.up * .2f;
        motes.transform.position = feet + Vector3.up * .3f;
        Keep(mist, undeathShown >= 1f);
        Keep(motes, undeathShown >= 1f);
        for (int i = 0; i < Bones; i++)
        {
            var bone = bones[i];
            if (bone == null) continue;
            if (!on)
            {
                Put(bone);
                continue;
            }
            if (bone.Start < 0f)
            {
                Raise(bone, i, feet, facing);
                // One just behind another; or, when they have risen already, straight to circling.
                bone.Start += formed ? -Gathered : i * .2f;
            }
            float age = Time.time - bone.Start;
            DrawBone(bone, i, age, feet);
            if (i == Bones - 1 && age >= Gathered) formed = true;
        }
    }

    // Out of sight, to start again from the ground.
    private static void Put(Bone bone)
    {
        foreach (var chunk in bone.Chunks)
        {
            chunk.Go.SetActive(false);
            chunk.Trail.emitting = false;
        }
        bone.Glow.enabled = bone.Flash.enabled = false;
        Keep(bone.Dust, false);
        Keep(bone.Splinters, false);
        bone.Start = -100f;
    }

    // A new place beside the character, its curve turned inwards like the ribs of something lying below.
    private static void Raise(Bone bone, int i, Vector3 feet, Quaternion facing)
    {
        bone.Start = Time.time;
        float angle = (i * 360f / Bones + UnityEngine.Random.Range(-30f, 30f)) * Mathf.Deg2Rad;
        float reach = UnityEngine.Random.Range(.85f, 1.2f);
        bone.Foot = feet + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * reach;
        bone.Size = UnityEngine.Random.Range(.75f, .95f);
        bone.Turn = Quaternion.Euler(0, 180f - angle * Mathf.Rad2Deg + UnityEngine.Random.Range(-30f, 30f), 0)
            * Quaternion.Euler(0, 0, UnityEngine.Random.Range(4f, 18f));
        // The light is painted on, from over the viewer’s left shoulder, however the bone is turned.
        var light = Quaternion.Inverse(bone.Turn) * (facing * new Vector3(-.45f, .6f, -.65f));
        var shaded = bone.Shape.Shade(new System.Numerics.Vector3(light.x, light.y, light.z));
        bool linear = LinearColour();
        foreach (var chunk in bone.Chunks)
        {
            var colours = new Color[chunk.Shape.Points.Length];
            for (int v = 0; v < colours.Length; v++)
            {
                // A broken end shows dark marrow with the green still in it.
                var c = chunk.Shape.Inside[v] ? new System.Numerics.Vector3(.2f, .55f, .32f) : shaded[chunk.Shape.Source[v]];
                colours[v] = linear
                    ? new Color(Mathf.Pow(c.X, 2.2f), Mathf.Pow(c.Y, 2.2f), Mathf.Pow(c.Z, 2.2f), 1f)
                    : new Color(c.X, c.Y, c.Z, 1f);
            }
            chunk.Mesh.colors = colours;
            chunk.Trail.emitting = false;
            chunk.Trail.Clear();
        }
    }

    private static bool LinearColour()
    {
        try { return QualitySettings.activeColorSpace == ColorSpace.Linear; }
        catch (NotSupportedException) { return true; }
    }

    // The ground hides whatever is still below it, so lifting the bone is all it takes to make it grow out of the floor.
    private static void DrawBone(Bone bone, int i, float age, Vector3 feet)
    {
        bool up = age >= 0f;
        float rise = Mathf.Clamp01(age / Rising);
        rise = 1f - (1f - rise) * (1f - rise) * (1f - rise);
        // It shudders as it forces its way through, and harder just before it gives.
        float strain = age < Rising ? 1f - age / Rising : age < Shatter ? (age - Rising) / (Shatter - Rising) : 0f;
        float shake = Mathf.Sin(age * 75f) * .022f * strain;
        var origin = bone.Foot + new Vector3(shake, -bone.Size * 1.05f * (1f - rise), shake * .6f);
        var middle = bone.Foot + Vector3.up * (bone.Size * .45f);

        for (int j = 0; j < Pieces; j++)
        {
            var chunk = bone.Chunks[j];
            chunk.Go.SetActive(up);
            if (!up)
            {
                chunk.Trail.emitting = false;
                continue;
            }
            var c = chunk.Shape.Centre;
            var whole = origin + bone.Turn * (new Vector3(c.X, c.Y, c.Z) * bone.Size);
            var at = whole;
            var turn = bone.Turn;
            float scale = bone.Size;
            if (age >= Shatter)
            {
                // Its own path round the character: the twelve pieces are spread evenly, at differing heights.
                int k = i * Pieces + j;
                float angle = Time.time * 1.5f + k * Mathf.PI * 2f / (Bones * Pieces);
                float reach = .62f + .16f * (k % 3);
                float height = .6f + Mathf.Repeat(k * .618f, 1f) * 1.05f + .1f * Mathf.Sin(Time.time * 2.2f + k);
                var ride = feet + new Vector3(Mathf.Cos(angle) * reach, height, Mathf.Sin(angle) * reach);
                // Thrown apart and upwards first, then drawn in.
                float flown = Mathf.Clamp01((age - Shatter) / (Gathered - Shatter));
                flown = flown * flown * (3f - 2f * flown);
                var thrown = whole + (whole - middle).normalized * .7f + Vector3.up * .9f;
                at = Vector3.Lerp(Vector3.Lerp(whole, thrown, flown), Vector3.Lerp(thrown, ride, flown), flown);
                var axis = new Vector3(Mathf.Sin(k * 2.1f), .6f, Mathf.Cos(k * 3.7f)).normalized;
                turn = Quaternion.AngleAxis((age - Shatter) * (110f + 25f * (k % 4)), axis) * bone.Turn;
                scale = bone.Size * (1f - .45f * flown);
            }
            chunk.Go.transform.position = at;
            chunk.Go.transform.rotation = turn;
            chunk.Go.transform.localScale = Vector3.one * scale;
            chunk.Trail.transform.position = at;
            chunk.Trail.emitting = age >= Shatter;
        }

        Keep(bone.Dust, up && age < Rising);
        Keep(bone.Splinters, up && age >= Shatter && age < Shatter + .08f);
        bone.Dust.transform.position = bone.Foot + Vector3.up * .08f;
        bone.Splinters.transform.position = middle;
        // The earth splits open in green light where it comes through, and closes once the bone has gone.
        float open = up ? Mathf.Clamp01((Gathered - age) / (Gathered - Shatter)) : 0f;
        bone.Glow.enabled = open > 0f;
        bone.Glow.transform.position = bone.Foot + Vector3.up * .06f;
        bone.Glow.transform.rotation = Quaternion.Euler(90, 0, 0);
        GasparSprites.SetWidth(bone.Glow, bone.Size * (.65f + .25f * strain));
        bone.Glow.color = new Color(.25f, 1f, .5f, .7f * open * undeathShown);
        float burst = (age - Shatter) / .28f;
        bone.Flash.enabled = up && burst >= 0f && burst < 1f;
        if (!bone.Flash.enabled) return;
        bone.Flash.transform.position = middle;
        GasparSprites.SetWidth(bone.Flash, .5f + 1.1f * burst);
        bone.Flash.color = new Color(.5f, 1f, .7f, .9f * (1f - burst));
    }

    // Solid shapes need a shader that writes depth, which the sprite shaders do not; this one is built into Unity.
    private static void CreateBones(Transform parent)
    {
        var shader = Shader.Find("Hidden/Internal-Colored");
        if (shader == null || !shader.isSupported)
        {
            Main.logger_instance?.Warning("Uhkeiros effects: no shader for the bones; they are left out.");
            return;
        }
        boneMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave, renderQueue = 2450 };
        boneMaterial.SetFloat("_SrcBlend", (float)BlendMode.One);
        boneMaterial.SetFloat("_DstBlend", (float)BlendMode.Zero);
        boneMaterial.SetFloat("_Cull", (float)CullMode.Off);
        boneMaterial.SetFloat("_ZWrite", 1f);
        boneMaterial.SetFloat("_ZTest", (float)CompareFunction.LessEqual);
        boneMaterial.color = Color.white;
        for (int i = 0; i < Bones; i++)
        {
            var bone = new Bone
            {
                Shape = new DragonBoneShape(i % DragonBoneShape.Kinds),
                Glow = Sprite("Bone_Glow", glowSprite, additive, 2),
                Flash = Sprite("Bone_Flash", glowSprite, additive, 9),
                Dust = Fire(parent, "Bone_Dust", flame, .12f, .28f, .3f, .6f, 28f, .12f, -.12f, 7),
                Splinters = Fire(parent, "Bone_Splinters", spark, .05f, .13f, .3f, .65f, 320f, .15f, .8f, 8),
            };
            var thrown = bone.Splinters.main;
            thrown.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3.5f);
            for (int j = 0; j < Pieces; j++) bone.Chunks[j] = CreateChunk(parent, bone.Shape.Break(j));
            bones[i] = bone;
        }
    }

    private static Chunk CreateChunk(Transform parent, DragonBoneShape.Piece shape)
    {
        var points = new Vector3[shape.Points.Length];
        for (int v = 0; v < points.Length; v++) points[v] = new Vector3(shape.Points[v].X, shape.Points[v].Y, shape.Points[v].Z);
        var mesh = new Mesh { hideFlags = HideFlags.HideAndDontSave };
        mesh.vertices = points;
        mesh.triangles = shape.Triangles;
        var go = new GameObject("Dragon_Bone");
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = boneMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        go.SetActive(false);
        return new Chunk { Go = go, Mesh = mesh, Shape = shape, Trail = Trail(parent, "Bone_Trail", .045f, .25f) };
    }

    private static void Create()
    {
        circleSprite = OrbArt.Named("uhkeiros_circle");
        soulSprite = OrbArt.Named("uhkeiros_soulskull");
        slashSprite = OrbArt.Named("uhkeiros_slash");
        var puff = OrbArt.Named("rahyeh_flamepuff");
        if (circleSprite == null || soulSprite == null || slashSprite == null || puff == null)
            throw new InvalidOperationException("The Uhkeiros effect art is missing.");
        glowSprite = GasparSprites.Glow();
        material = GasparSprites.Material(false);
        additive = GasparSprites.Material(true);
        streak = GasparSprites.Material(true);
        streak.mainTexture = Texture2D.whiteTexture;
        flame = GasparSprites.Material(true);
        flame.mainTexture = puff.texture;
        spark = GasparSprites.Material(true);
        spark.mainTexture = glowSprite.texture;
        root = new GameObject("Uhkeiros_Effects") { hideFlags = HideFlags.HideAndDontSave };
        var parent = root.transform;
        circleGlow = Sprite("Circle_Glow", glowSprite, additive, 0);
        circle = Sprite("Circle", circleSprite, material, 1);
        for (int i = 0; i < rim.Length; i++)
            rim[i] = Fire(parent, "Rim_Fire", flame, .2f, .45f, .35f, .8f, 22f, .1f, -.15f, 3);
        for (int i = 0; i < Souls; i++)
            souls[i] = new Wisp
            {
                Glow = Sprite("Soul_Glow", glowSprite, additive, 4),
                Art = Sprite("Soul", soulSprite, material, 6),
                Trail = Trail(parent, "Soul_Trail", .18f, .45f),
                Fire = Fire(parent, "Soul_Fire", flame, .09f, .18f, .25f, .45f, 14f, .05f, -.08f, 5),
            };
        CreateBones(parent);
        for (int i = 0; i < SlashPool; i++) slashes[i] = new Cut { Art = Sprite("Slash", slashSprite, additive, 10) };
        mist = Fire(parent, "Mist", flame, .45f, .9f, .9f, 1.6f, 10f, .75f, -.02f, 2);
        motes = Fire(parent, "Motes", spark, .05f, .11f, .9f, 1.6f, 12f, .65f, -.1f, 6);
    }

    private static SpriteRenderer Sprite(string name, Sprite sprite, Material drawnWith, int order)
    {
        var renderer = GasparSprites.Create(name, root.transform, sprite, drawnWith, order);
        renderer.enabled = false;
        return renderer;
    }

    private static ParticleSystem Fire(Transform parent, string name, Material drawnWith, float smallest, float largest,
        float shortest, float longest, float rate, float radius, float rise, int order)
    {
        var system = SoulpinStrikeEffects.Emitter(parent, name, drawnWith, order);
        var main = system.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(shortest, longest);
        main.startSpeed = new ParticleSystem.MinMaxCurve(.02f, .15f);
        main.startSize = new ParticleSystem.MinMaxCurve(smallest, largest);
        main.startRotation = new ParticleSystem.MinMaxCurve(-.3f, .3f);
        // The mist is kept faint; the rest burns bright.
        float solid = name == "Mist" ? .22f : .9f;
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(.12f, .85f, .38f, solid), new Color(.6f, 1f, .72f, solid));
        main.gravityModifier = new ParticleSystem.MinMaxCurve(rise);
        main.maxParticles = 80;
        var emission = system.emission;
        emission.rateOverTime = new ParticleSystem.MinMaxCurve(rate);
        var shape = system.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = radius;
        return system;
    }

    private static TrailRenderer Trail(Transform parent, string name, float width, float seconds)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var trail = go.AddComponent<TrailRenderer>();
        trail.sharedMaterial = streak;
        trail.time = seconds;
        trail.minVertexDistance = .04f;
        trail.startWidth = width;
        trail.endWidth = 0f;
        trail.shadowCastingMode = ShadowCastingMode.Off;
        trail.receiveShadows = false;
        trail.sortingOrder = 4;
        trail.colorGradient = SoulpinStrikeEffects.Gradient(new Color(.45f, 1f, .65f), new Color(.05f, .55f, .3f));
        trail.emitting = false;
        return trail;
    }

    // Nothing shown, and every effect starts again from nothing when it next is.
    private static void Hide()
    {
        if (root == null) return;
        blightShown = harvestShown = undeathShown = 0f;
        for (int i = 0; i < SlashPool; i++) slashes[i].Start = 0f;
        foreach (var renderer in root.GetComponentsInChildren<SpriteRenderer>()) renderer.enabled = false;
        foreach (var system in root.GetComponentsInChildren<ParticleSystem>()) Keep(system, false);
        foreach (var trail in root.GetComponentsInChildren<TrailRenderer>()) trail.emitting = false;
        foreach (var bone in bones)
            if (bone != null) Put(bone);
    }

    internal static void Clear()
    {
        if (root != null) Object.Destroy(root);
        foreach (var bone in bones)
        {
            if (bone == null) continue;
            foreach (var chunk in bone.Chunks)
                if (chunk?.Mesh != null) Object.Destroy(chunk.Mesh);
        }
        if (boneMaterial != null) Object.Destroy(boneMaterial);
        boneMaterial = null;
        Array.Clear(bones);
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
        blightShown = harvestShown = undeathShown = 0f;
        Array.Clear(souls);
        Array.Clear(rim);
        Array.Clear(slashes);
        // OrbArt owns the cached generated textures.
    }
}
