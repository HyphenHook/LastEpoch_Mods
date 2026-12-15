using System;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UnityEngine.Rendering;

namespace LastEpoch_Hud.Presentation.Overlays;

/// <summary>What Gaspar's effects share: their materials, a soft glow sprite and sprite objects.</summary>
internal static class GasparSprites
{
    internal static Material Material(bool additive)
    {
        var names = additive
            ? new[] { "Legacy Shaders/Particles/Additive", "Particles/Additive", "Sprites/Default" }
            : new[] { "Sprites/Default" };
        foreach (string name in names)
        {
            var shader = Shader.Find(name);
            if (shader != null && shader.isSupported) return new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        }
        throw new InvalidOperationException("No supported sprite shader is loaded.");
    }

    internal static SpriteRenderer Create(string name, Transform parent, Sprite sprite, Material material, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.sortingOrder = order;
        return renderer;
    }

    /// <summary>Scales a sprite to this width in metres.</summary>
    internal static void SetWidth(SpriteRenderer renderer, float width)
    {
        float scale = width / renderer.sprite.bounds.size.x;
        renderer.transform.localScale = new Vector3(scale, scale, scale);
    }

    /// <summary>A white radial falloff, tinted by the renderer's colour.</summary>
    internal static Sprite Glow()
    {
        const int size = 64;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "Gaspar_Glow", hideFlags = HideFlags.HideAndDontSave,
            wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
        };
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = (x + .5f) / (size / 2f) - 1;
            float dy = (y + .5f) / (size / 2f) - 1;
            float falloff = Mathf.Clamp01(1 - Mathf.Sqrt(dx * dx + dy * dy));
            pixels[y * size + x] = new Color(1f, 1f, 1f, falloff * falloff);
        }
        texture.SetPixels(new Il2CppStructArray<Color>(pixels));
        texture.Apply(false, true);
        var sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), size);
        sprite.hideFlags = HideFlags.HideAndDontSave;
        return sprite;
    }
}
