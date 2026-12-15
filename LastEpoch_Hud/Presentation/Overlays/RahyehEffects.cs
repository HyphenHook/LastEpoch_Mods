using System;
using Il2Cpp;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using LastEpoch_Hud.Scripts;
using LastEpoch_Hud.Scripts.Core.Rahyeh;
using LastEpoch_Hud.Scripts.Mods.Character.Rahyeh;
using LastEpoch_Hud.Scripts.Mods.Items.Crafting;
using LastEpoch_Hud.Scripts.Mods.Items.Jewels;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LastEpoch_Hud.Presentation.Overlays;

/// <summary>
/// The golden fire of Heart of Solarum. Rahyeh’s Sunfall: when it takes hold, a golden sun falls and is absorbed into you,
/// and each patch of Solar Ground splits the earth with glowing
/// golden cracks. Rahyeh’s Glory: a solar flare burns behind
/// you, and your hits shed golden fire from the enemy.
/// The flare stands behind the character’s head, facing the way the head faces. Rahyeh’s Endless Sky: small burning feathers spiral around you.
/// A burst of fire marks an enemy that starts to Combust or is Ignited for hitting you. All sprites are pooled.
/// </summary>
internal static class RahyehEffects
{
    private const int Feathers = 9, Trail = 3, Tongues = 9, BurstPool = 16, StrikePool = 14, Sparks = 9, Motes = 22;
    private const float BurstLife = .4f, RiseSeconds = .4f, FallSeconds = 1.2f, AbsorbSeconds = 1.3f, StrikeLife = .6f, SunHeight = 6.5f;
    private const string ShineName = "Rahyeh_Shine";
    private static readonly Color Gold = new(1f, .72f, .16f, 1f);

    private sealed class Patch
    {
        internal SpriteRenderer Crack, Light;
    }

    private sealed class Blast
    {
        internal SpriteRenderer Art;
        internal Vector3 Origin;
        internal float Start, Turn;
        internal bool Active;
    }

    private sealed class Strike
    {
        internal SpriteRenderer Flash;
        internal readonly SpriteRenderer[] Embers = new SpriteRenderer[Sparks];
        internal Vector3 Origin;
        internal float Start;
        internal int Seed;
        internal bool Active;
    }

    private static readonly System.Collections.Generic.List<Patch> pool = new();
    private static readonly SpriteRenderer[] feathers = new SpriteRenderer[Feathers], trails = new SpriteRenderer[Feathers * Trail];
    private static readonly SpriteRenderer[] tongues = new SpriteRenderer[Tongues], motes = new SpriteRenderer[Motes];
    private static readonly System.Collections.Generic.List<GameObject> shine = new();
    private static SpriteRenderer beam, corona, shockwave;
    private static GameObject mount;
    private static Transform head;
    private static Vector3 faceAxis, facingBefore;
    private static Material shineMaterial;
    private static bool shone;
    private static readonly System.Collections.Generic.List<Actor> burners = new();
    private static readonly Blast[] blasts = new Blast[BurstPool];
    private static readonly Strike[] strikes = new Strike[StrikePool];
    private static SpriteRenderer sun, sunGlow, absorb, flare, flareGlow;
    private static GameObject root;
    private static Material material, additive;
    private static Sprite crackSprite, sunSprite, flareSprite, featherSprite, burstSprite, glowSprite;
    private static Sprite[] flameFrames;
    private static float sunStart = -100f, flareShown;
    private static int strikeCount;
    private static Actor bonesOf;
    private static Animator model;
    private static bool wornBefore, unavailable;

    internal static void Tick()
    {
        if (!Scenes.IsGameScene())
        {
            RahyehCombat.Bursts.Clear();
            RahyehCombat.Strikes.Clear();
            wornBefore = false;
            Clear();
            return;
        }
        var camera = Camera.main;
        var player = Refs_Manager.player_actor;
        bool alive = !player.IsNullOrDestroyed() && !player.health.IsNullOrDestroyed() && player.health.currentHealth > 0;
        bool glory = alive && RahyehBuffs.IsActive(player, RahyehBuffKind.Glory);
        bool sky = alive && RahyehBuffs.IsActive(player, RahyehBuffKind.Sky);
        WatchSunfall(alive && (RahyehHeart.WornMask & (1 << (int)RahyehBuffKind.Sunfall)) != 0);
        bool falling = Time.time - sunStart < FallSeconds + AbsorbSeconds;
        SunfallGround.CollectBurning(burners);
        SolarFlames.Show(burners);
        bool wanted = glory || sky || falling || SunfallGround.Field.Patches.Count > 0 || RahyehCombat.Bursts.Count > 0
            || RahyehCombat.Strikes.Count > 0;
        if (!unavailable && camera != null && wanted && root == null)
        {
            try { Create(); }
            catch (Exception ex)
            {
                Clear();
                unavailable = true;
                Main.logger_instance?.Warning("Heart of Solarum effects: " + ex.Message);
            }
        }
        if (root != null && camera != null)
        {
            foreach (var position in RahyehCombat.Bursts) Spawn(position);
            foreach (var position in RahyehCombat.Strikes) SpawnStrike(position);
        }
        RahyehCombat.Bursts.Clear();
        RahyehCombat.Strikes.Clear();
        if (root == null || camera == null) return;
        var facing = camera.transform.rotation;
        Vector3 feet = alive ? player.position() : Vector3.zero;
        Vector3 toward = -camera.transform.forward * .6f;
        DrawGround(facing);
        DrawSunfall(alive, feet, facing, toward);
        DrawFlare(glory, alive ? player : null);
        DrawShine(alive ? player : null);
        DrawFeathers(sky, feet, facing);
        DrawBursts(facing, toward);
        DrawStrikes(facing, toward);
    }

    private static void WatchSunfall(bool worn)
    {
        if (worn && !wornBefore) sunStart = Time.time;
        if (!worn) sunStart = -100f;
        wornBefore = worn;
    }

    // The sun swells into being high above, hangs a moment, then plunges.
    private static float Plunge(float age) => Mathf.Pow(Mathf.Clamp01((age - RiseSeconds) / (FallSeconds - RiseSeconds)), 2.2f);

    private static Vector3 Falling(Vector3 chest, float age) => chest + Vector3.up * (SunHeight * (1f - Plunge(age)));

    // A shaft of light marks the spot, the sun forms above and plunges down it, shedding fire. At the chest it is drawn
    // in: light streams into the body, a ring of fire runs out along the ground and the character glows gold.
    private static void DrawSunfall(bool alive, Vector3 feet, Quaternion facing, Vector3 toward)
    {
        float age = Time.time - sunStart;
        bool shown = alive && age >= 0f && age < FallSeconds + AbsorbSeconds;
        float sink = Mathf.Clamp01((age - FallSeconds) / .45f);
        sun.enabled = corona.enabled = sunGlow.enabled = shown && sink < 1f;
        beam.enabled = shown && age < FallSeconds + .5f;
        absorb.enabled = shockwave.enabled = shown && age >= FallSeconds;
        foreach (var mote in motes) mote.enabled = shown;
        Vector3 chest = feet + Vector3.up * 1.1f;
        Vector3 at = Falling(chest, age) + toward;
        SunTrail.Follow(at, shown && age >= RiseSeconds && age < FallSeconds);
        if (!shown) return;
        float born = Mathf.Clamp01(age / RiseSeconds);
        // Swells a little past its size as it forms.
        float swell = born * (1f + .35f * Mathf.Sin(born * Mathf.PI));
        float size = 3f * swell * (1f - sink * sink);
        float beat = .5f + .5f * Mathf.Sin(age * 22f);
        sun.transform.position = at;
        sun.transform.rotation = facing * Quaternion.Euler(0, 0, age * 190f);
        GasparSprites.SetWidth(sun, size);
        sun.color = new Color(1f, 1f, 1f, born);
        corona.transform.position = at;
        corona.transform.rotation = facing * Quaternion.Euler(0, 0, -age * 120f);
        GasparSprites.SetWidth(corona, size * (1.15f + .1f * beat));
        corona.color = new Color(1f, .75f, .2f, .85f * born * (1f - sink));
        sunGlow.transform.position = at;
        sunGlow.transform.rotation = facing;
        GasparSprites.SetWidth(sunGlow, size * (1.9f + .2f * beat));
        sunGlow.color = new Color(1f, .66f, .1f, .75f * born * (1f - sink));
        float shaft = Mathf.Clamp01(age / .3f) * (1f - Mathf.Clamp01((age - FallSeconds) / .5f));
        beam.transform.position = feet + Vector3.up * (SunHeight * .5f) + toward * .5f;
        beam.transform.rotation = facing;
        beam.transform.localScale = Vector3.one;
        GasparSprites.SetWidth(beam, 1.1f + 2.2f * Mathf.Clamp01((age - FallSeconds + .1f) / .25f));
        var scale = beam.transform.localScale;
        beam.transform.localScale = new Vector3(scale.x, scale.y * (SunHeight * 1.8f / Mathf.Max(.1f, beam.sprite.bounds.size.x * scale.x)), scale.z);
        beam.color = new Color(1f, .78f, .25f, .45f * shaft);
        var right = facing * Vector3.right;
        for (int i = 0; i < Motes; i++)
        {
            var mote = motes[i];
            float angle = i * 2.39996f;
            if (age < FallSeconds)
            {
                mote.enabled = false;
                continue;
            }
            // Light drawn in from all round, spiralling into the chest.
            float t = (age - FallSeconds - Hash(i + 200) * .35f) / .5f;
            mote.enabled = t > 0f && t < 1f;
            if (!mote.enabled) continue;
            float reach = (1.6f + .9f * Hash(i + 210)) * (1f - t * t);
            float turn = angle + t * 3.5f;
            mote.transform.position = chest + toward * .5f
                + new Vector3(Mathf.Cos(turn) * reach, (Hash(i + 220) - .5f) * 2.2f * (1f - t), Mathf.Sin(turn) * reach);
            GasparSprites.SetWidth(mote, .34f * (1f - .6f * t));
            mote.color = new Color(1f, .82f, .25f, Mathf.Clamp01(t * 4f));
            mote.transform.rotation = facing;
        }
        if (!absorb.enabled) return;
        float flash = Mathf.Clamp01((age - FallSeconds - .3f) / .5f);
        absorb.enabled = age - FallSeconds >= .3f && flash < 1f;
        absorb.transform.position = chest + toward;
        absorb.transform.rotation = facing * Quaternion.Euler(0, 0, flash * 70f);
        GasparSprites.SetWidth(absorb, Mathf.Lerp(1.5f, 5.5f, Mathf.Sqrt(flash)));
        absorb.color = new Color(1f, .9f, .6f, 1f - flash);
        float wave = Mathf.Clamp01((age - FallSeconds) / .7f);
        shockwave.enabled = wave < 1f;
        shockwave.transform.position = feet + Vector3.up * .12f;
        shockwave.transform.rotation = Quaternion.Euler(90, age * 60f, 0);
        GasparSprites.SetWidth(shockwave, Mathf.Lerp(1f, 7f, 1f - (1f - wave) * (1f - wave)));
        shockwave.color = new Color(1f, .85f, .45f, 1f - wave);
    }

    // The character glows gold as the sun goes into them: a second copy of their meshes, drawn additively.
    private static void DrawShine(Actor player)
    {
        float age = Time.time - sunStart - FallSeconds - .1f;
        if (player == null || age < 0f || age > 1.4f)
        {
            RemoveShine();
            if (age < 0f) shone = false;
            return;
        }
        if (!shone)
        {
            shone = true;
            shineMaterial ??= GasparSprites.Material(true);
            foreach (var source in player.gameObject.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (source == null || source.gameObject.name == ShineName || !source.enabled || source.sharedMesh == null) continue;
                var go = new GameObject(ShineName) { layer = source.gameObject.layer };
                go.transform.SetParent(source.transform, false);
                var copy = go.AddComponent<SkinnedMeshRenderer>();
                copy.sharedMesh = source.sharedMesh;
                copy.bones = source.bones;
                copy.rootBone = source.rootBone;
                copy.localBounds = source.localBounds;
                var materials = new Il2CppReferenceArray<Material>(source.sharedMesh.subMeshCount);
                for (int i = 0; i < materials.Length; i++) materials[i] = shineMaterial;
                copy.sharedMaterials = materials;
                copy.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                copy.receiveShadows = false;
                shine.Add(go);
            }
        }
        if (shineMaterial == null) return;
        float strength = Mathf.Clamp01(age / .2f) * Mathf.Clamp01((1.4f - age) / .9f);
        var tint = new Color(1f, .66f, .08f, .7f * strength);
        shineMaterial.SetColor("_TintColor", tint);
        shineMaterial.color = tint;
    }

    private static void RemoveShine()
    {
        foreach (var go in shine)
            if (go != null) Object.Destroy(go);
        shine.Clear();
    }

    // The earth is split with glowing golden cracks where each patch of Solar Ground lies.
    private static void DrawGround(Quaternion facing)
    {
        var patches = SunfallGround.Field.Patches;
        double clock = Time.timeAsDouble;
        float life = RahyehValues.GroundSeconds, radius = RahyehValues.GroundRadius;
        while (pool.Count < patches.Count) pool.Add(Make(pool.Count));
        for (int i = 0; i < pool.Count; i++)
        {
            var view = pool[i];
            Show(view, i < patches.Count);
            if (i >= patches.Count) continue;
            var patch = patches[i];
            float age = (float)(clock - patch.Born);
            float alpha = Mathf.Clamp01(age / .06f) * Mathf.Clamp01((life - age) / .45f);
            var origin = new Vector3(patch.X, patch.Y, patch.Z);
            // The cracks stay where they opened; each patch a hair above the one before, so overlaps do not flicker.
            view.Crack.transform.position = origin + Vector3.up * (.04f + (patch.Id % 16) * .002f);
            view.Crack.transform.rotation = Quaternion.Euler(90, Hash(patch.Id) * 360f, 0);
            GasparSprites.SetWidth(view.Crack, radius * 2.7f * Mathf.Lerp(.35f, 1f, Mathf.Clamp01(age / .18f)));
            view.Crack.color = new Color(1f, .8f, .45f, alpha);
            view.Light.enabled = patch.Id % 2 == 0;
            view.Light.transform.position = origin + Vector3.up * .08f;
            view.Light.transform.rotation = Quaternion.Euler(90, 0, 0);
            GasparSprites.SetWidth(view.Light, radius * 2.2f);
            view.Light.color = new Color(1f, .55f, .05f, (.35f + .15f * Mathf.Sin(Time.time * 9f + patch.Id)) * alpha);
        }
    }

    // The character models are not humanoid rigs, so the head is found by the joint’s name, among the joints the body is
    // drawn with.
    private static Transform Head(Transform body)
    {
        Transform best = null;
        int bestRank = 0;
        var names = new System.Collections.Generic.List<string>();
        foreach (var mesh in body.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (mesh == null || !mesh.enabled || mesh.bones == null) continue;
            foreach (var bone in mesh.bones)
            {
                if (bone == null) continue;
                string name = bone.name.ToLowerInvariant();
                // The head joint, else another joint of the head, else the neck, else the chest.
                int rank = name == "head_jnt" || name == "head" ? 4
                    : name.Contains("head") ? 3
                    : name.StartsWith("neck", StringComparison.Ordinal) ? 2
                    : name == "chest_jnt" ? 1 : 0;
                if (rank > 0 && !names.Contains(bone.name)) names.Add(bone.name);
                if (rank <= bestRank) continue;
                best = bone;
                bestRank = rank;
            }
        }
        Main.logger_instance?.Msg("Rahyeh’s Glory flare: behind " + (best != null ? best.name : "the model itself")
            + " (joints found: " + string.Join(", ", names) + ")");
        return best != null ? best : body;
    }

    // Which of the joint’s own axes points out of the face: the one nearest the way the body faces.
    private static Vector3 FaceAxis(Transform joint, Vector3 forward)
    {
        var best = Vector3.forward;
        float most = float.MinValue;
        foreach (var axis in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back })
        {
            float along = Vector3.Dot(joint.TransformDirection(axis), forward);
            if (along <= most) continue;
            most = along;
            best = axis;
        }
        return best;
    }

    private static void Mount(Actor player)
    {
        if (player == bonesOf && mount != null) return;
        Unmount();
        bonesOf = player;
        model = player.gameObject.GetComponentInChildren<Animator>();
        var body = model.IsNullOrDestroyed() ? player.transform : model.transform;
        head = Head(body);
        facingBefore = new Vector3(body.forward.x, 0f, body.forward.z).normalized;
        if (facingBefore.sqrMagnitude < .5f) facingBefore = Vector3.forward;
        faceAxis = FaceAxis(head, facingBefore);
        mount = new GameObject("Rahyeh_Flare_Mount") { hideFlags = HideFlags.HideAndDontSave };
        flare = MountedSprite("Flare", flareSprite, material, 1);
        flareGlow = MountedSprite("Flare_Glow", flareSprite, additive, 0);
        for (int i = 0; i < Tongues; i++) tongues[i] = MountedSprite("Tongue_" + i, flameFrames[0], material, 2);
    }

    // Behind the head and turned as the head is turned, but kept upright.
    private static void FollowHead(Actor player)
    {
        if (head == null) return;
        var forward = head.TransformDirection(faceAxis);
        forward.y = 0f;
        // Looking straight up or down gives no heading; the last one is kept.
        if (forward.sqrMagnitude > .04f) facingBefore = forward.normalized;
        float height = head.name.ToLowerInvariant().Contains("head") ? head.position.y : player.position().y + 1.8f;
        var at = new Vector3(head.position.x, height, head.position.z) - facingBefore * .6f + Vector3.up * .05f;
        mount.transform.SetPositionAndRotation(at, Quaternion.LookRotation(facingBefore));
    }

    private static SpriteRenderer MountedSprite(string name, Sprite sprite, Material drawnWith, int order)
    {
        var renderer = GasparSprites.Create(name, mount.transform, sprite, drawnWith, order);
        renderer.gameObject.hideFlags = HideFlags.HideAndDontSave;
        return renderer;
    }

    private static void Unmount()
    {
        if (mount != null) Object.Destroy(mount);
        mount = null;
        head = null;
        bonesOf = null;
        flare = flareGlow = null;
        Array.Clear(tongues);
    }

    private static void DrawFlare(bool on, Actor player)
    {
        flareShown = Mathf.MoveTowards(flareShown, on ? 1f : 0f, Time.deltaTime * 2f);
        if (flareShown <= 0f || player == null)
        {
            Unmount();
            return;
        }
        Mount(player);
        FollowHead(player);
        float pulse = .5f + .5f * Mathf.Sin(Time.time * 3.1f);
        Place(flare, Vector3.zero, Time.time * 22f, 1.5f + .06f * pulse);
        flare.color = new Color(1f, 1f, 1f, .92f * flareShown);
        Place(flareGlow, new Vector3(0f, 0f, -.03f), -Time.time * 14f, 1.75f + .14f * pulse);
        flareGlow.color = new Color(1f, .6f, .08f, (.3f + .2f * pulse) * flareShown);
        for (int i = 0; i < Tongues; i++)
        {
            var tongue = tongues[i];
            // Flames licking up from the upper half of the ring, in the flat of the flare.
            float angle = Mathf.Lerp(-.15f, 1.15f, i / (float)(Tongues - 1)) * Mathf.PI;
            float cycle = Time.time * (1.2f + .7f * Hash(i)) + Hash(i + 5);
            float life = cycle - Mathf.Floor(cycle);
            tongue.sprite = flameFrames[(Mathf.FloorToInt(Time.time * 14f) + i * 5) % flameFrames.Length];
            var at = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * (.43f + .08f * life) + new Vector3(0f, .15f * life, -.01f);
            Place(tongue, at, 0f, .29f * (1f - .5f * life));
            tongue.color = new Color(1f, 1f, 1f, Mathf.Sin(life * Mathf.PI) * flareShown);
        }
    }

    private static void Place(SpriteRenderer sprite, Vector3 at, float turn, float width)
    {
        sprite.transform.localPosition = at;
        sprite.transform.localRotation = Quaternion.Euler(0, 0, turn);
        GasparSprites.SetWidth(sprite, width);
    }

    // Where one feather is at a time. Each has its own distance, height, pace and drift, so they never line up.
    private static Vector3 FeatherPosition(int i, float time)
    {
        float angle = time * (1.1f + 1.3f * Hash(i + 11)) + Hash(i + 23) * Mathf.PI * 2f;
        float radius = .32f + .34f * Hash(i + 37) + .08f * Mathf.Sin(time * (1.3f + Hash(i)) + i * 2.1f);
        float height = .35f + 1.45f * Hash(i + 41) + .28f * Mathf.Sin(time * (.7f + .8f * Hash(i + 53)) + Hash(i + 61) * 6.3f);
        return new Vector3(Mathf.Cos(angle) * radius, height, Mathf.Sin(angle) * radius * (.65f + .3f * Hash(i + 71)));
    }

    private static void DrawFeathers(bool on, Vector3 feet, Quaternion facing)
    {
        for (int i = 0; i < Feathers; i++)
        {
            var feather = feathers[i];
            feather.enabled = on;
            for (int k = 0; k < Trail; k++) trails[i * Trail + k].enabled = on;
            if (!on) continue;
            var local = FeatherPosition(i, Time.time);
            var heading = Quaternion.Inverse(facing) * (FeatherPosition(i, Time.time + .03f) - local);
            float size = .17f + .15f * Hash(i + 83);
            float flicker = .85f + .15f * Mathf.Sin(Time.time * 7f + i * 1.7f);
            feather.transform.position = feet + local;
            // Quill first, so the tip and its fire trail behind. The painted feather leans 60 degrees.
            feather.transform.rotation = facing * Quaternion.Euler(0, 0, Mathf.Atan2(heading.y, heading.x) * Mathf.Rad2Deg + 120f
                + 14f * Mathf.Sin(Time.time * 2.3f + i * 2f));
            GasparSprites.SetWidth(feather, size);
            feather.color = new Color(1f, 1f, 1f, flicker);
            for (int k = 0; k < Trail; k++)
            {
                var ember = trails[i * Trail + k];
                ember.transform.position = feet + FeatherPosition(i, Time.time - (k + 1) * .06f);
                ember.transform.rotation = facing;
                GasparSprites.SetWidth(ember, size * (.55f - k * .12f));
                ember.color = new Color(1f, .68f - k * .1f, .12f, flicker * (.65f - k * .17f));
            }
        }
    }

    private static void Spawn(Vector3 position)
    {
        Blast chosen = null;
        foreach (var blast in blasts)
        {
            if (!blast.Active) { chosen = blast; break; }
            if (chosen == null || blast.Start < chosen.Start) chosen = blast;
        }
        chosen.Origin = position + Vector3.up * .9f;
        chosen.Start = Time.time;
        chosen.Turn = UnityEngine.Random.value * 360f;
        chosen.Active = true;
        chosen.Art.enabled = true;
    }

    private static void DrawBursts(Quaternion facing, Vector3 toward)
    {
        foreach (var blast in blasts)
        {
            if (!blast.Active) continue;
            float t = (Time.time - blast.Start) / BurstLife;
            if (t >= 1f)
            {
                blast.Active = false;
                blast.Art.enabled = false;
                continue;
            }
            blast.Art.transform.position = blast.Origin + toward;
            blast.Art.transform.rotation = facing * Quaternion.Euler(0, 0, blast.Turn);
            GasparSprites.SetWidth(blast.Art, Mathf.Lerp(.9f, 2.4f, Mathf.Sqrt(t)));
            blast.Art.color = new Color(1f, 1f, 1f, 1f - t * t);
        }
    }

    private static void SpawnStrike(Vector3 position)
    {
        Strike chosen = null;
        foreach (var strike in strikes)
        {
            if (!strike.Active) { chosen = strike; break; }
            if (chosen == null || strike.Start < chosen.Start) chosen = strike;
        }
        chosen.Origin = position + Vector3.up;
        chosen.Start = Time.time;
        chosen.Seed = ++strikeCount;
        chosen.Active = true;
    }

    // A golden flash where the weapon lands, then burning flecks thrown off the enemy that fall to the ground.
    private static void DrawStrikes(Quaternion facing, Vector3 toward)
    {
        foreach (var strike in strikes)
        {
            if (!strike.Active) continue;
            float age = Time.time - strike.Start;
            if (age >= StrikeLife) strike.Active = false;
            float flash = Mathf.Clamp01(age / .18f);
            strike.Flash.enabled = strike.Active && flash < 1f;
            strike.Flash.transform.position = strike.Origin + toward;
            strike.Flash.transform.rotation = facing * Quaternion.Euler(0, 0, Hash(strike.Seed) * 360f);
            GasparSprites.SetWidth(strike.Flash, .7f + .8f * flash);
            strike.Flash.color = new Color(1f, .82f, .3f, 1f - flash);
            for (int k = 0; k < Sparks; k++)
            {
                var ember = strike.Embers[k];
                ember.enabled = strike.Active;
                if (!strike.Active) continue;
                int seed = strike.Seed * 37 + k * 11;
                float angle = Hash(seed) * Mathf.PI * 2f, speed = .7f + 1.5f * Hash(seed + 1);
                float lift = .6f + 1.8f * Hash(seed + 2);
                var at = strike.Origin + new Vector3(Mathf.Cos(angle) * speed * age, lift * age - 6.5f * age * age, Mathf.Sin(angle) * speed * age);
                float t = age / StrikeLife;
                // Every third fleck is a lick of flame; the rest are sparks.
                bool flame = k % 3 == 0;
                ember.sprite = flame ? flameFrames[(Mathf.FloorToInt(Time.time * 16f) + k) % flameFrames.Length] : glowSprite;
                ember.transform.position = at + toward;
                ember.transform.rotation = facing;
                GasparSprites.SetWidth(ember, (flame ? .3f : .16f) * (1f - .6f * t));
                ember.color = flame ? new Color(1f, 1f, 1f, 1f - t * t) : new Color(Gold.r, Gold.g, Gold.b, 1f - t * t);
            }
        }
    }

    private static float Hash(int n) => Mathf.Repeat(Mathf.Sin(n * 12.9898f) * 43758.5453f, 1f);

    private static void Create()
    {
        crackSprite = OrbArt.Named("rahyeh_crack");
        sunSprite = OrbArt.Named("rahyeh_sun");
        flareSprite = OrbArt.Named("rahyeh_flare");
        featherSprite = OrbArt.Named("rahyeh_feather");
        burstSprite = OrbArt.Named("rahyeh_burst");
        flameFrames = OrbArt.Sheet("rahyeh_flame_flipbook", 4, 4);
        if (crackSprite == null || sunSprite == null || flareSprite == null || featherSprite == null || burstSprite == null
            || Array.Exists(flameFrames, frame => frame == null))
            throw new InvalidOperationException("The Heart of Solarum effect art is missing.");
        material = GasparSprites.Material(false);
        additive = GasparSprites.Material(true);
        glowSprite = GasparSprites.Glow();
        root = new GameObject("Rahyeh_Effects") { hideFlags = HideFlags.HideAndDontSave };
        for (int i = 0; i < Feathers; i++) feathers[i] = Hidden("Feather_" + i, featherSprite, material, 3);
        for (int i = 0; i < trails.Length; i++) trails[i] = Hidden("Trail_" + i, glowSprite, additive, 2);
        sunGlow = Hidden("Sun_Glow", glowSprite, additive, 6);
        beam = Hidden("Sun_Beam", glowSprite, additive, 4);
        corona = Hidden("Sun_Corona", flareSprite, additive, 6);
        shockwave = Hidden("Sun_Shockwave", flareSprite, additive, 1);
        for (int i = 0; i < Motes; i++) motes[i] = Hidden("Sun_Mote_" + i, glowSprite, additive, 8);
        sun = Hidden("Sun", sunSprite, material, 7);
        absorb = Hidden("Absorb", burstSprite, additive, 8);
        for (int i = 0; i < BurstPool; i++) blasts[i] = new Blast { Art = Hidden("Burst_" + i, burstSprite, additive, 4) };
        for (int i = 0; i < StrikePool; i++)
        {
            var strike = strikes[i] = new Strike { Flash = Hidden("Strike_" + i, burstSprite, additive, 4) };
            for (int k = 0; k < Sparks; k++) strike.Embers[k] = Hidden("Spark_" + i + "_" + k, glowSprite, material, 5);
        }
    }

    private static SpriteRenderer Hidden(string name, Sprite sprite, Material drawnWith, int order)
    {
        var renderer = GasparSprites.Create(name, root.transform, sprite, drawnWith, order);
        renderer.enabled = false;
        return renderer;
    }

    private static Patch Make(int index)
    {
        var patch = new Patch
        {
            Crack = Hidden("Crack_" + index, crackSprite, material, 0),
            Light = Hidden("Light_" + index, glowSprite, additive, 1),
        };
        return patch;
    }

    private static void Show(Patch patch, bool shown)
    {
        patch.Crack.enabled = patch.Light.enabled = shown;
    }

    internal static void Clear()
    {
        Unmount();
        SunTrail.Clear();
        RemoveShine();
        SolarFlames.Clear();
        if (shineMaterial != null) Object.Destroy(shineMaterial);
        shineMaterial = null;
        if (root != null) Object.Destroy(root);
        if (material != null) Object.Destroy(material);
        if (additive != null) Object.Destroy(additive);
        if (glowSprite != null)
        {
            Object.Destroy(glowSprite.texture);
            Object.Destroy(glowSprite);
        }
        pool.Clear();
        burners.Clear();
        Array.Clear(feathers);
        Array.Clear(trails);
        Array.Clear(motes);
        Array.Clear(blasts);
        Array.Clear(strikes);
        sun = sunGlow = absorb = beam = corona = shockwave = null;
        root = null;
        material = additive = null;
        crackSprite = sunSprite = flareSprite = featherSprite = burstSprite = glowSprite = null;
        flameFrames = null;
        flareShown = 0f;
        model = null;
        unavailable = false;
        // OrbArt owns the cached generated textures.
    }
}
