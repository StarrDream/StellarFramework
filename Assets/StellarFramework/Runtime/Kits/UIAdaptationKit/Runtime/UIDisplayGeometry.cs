using System;
using System.Collections.Generic;
using UnityEngine;

namespace StellarFramework.UI.Adaptation
{
    /// <summary>
    /// Hardware screen rounded-corner radii in screen pixels (for Android 12+ WindowInsets.getRoundedCorner,
    /// iOS/mobile fallback ratios, or explicit test/preview simulation).
    /// </summary>
    public readonly struct UIRoundedCornerInsets : IEquatable<UIRoundedCornerInsets>
    {
        /// <summary>
        /// Exact inscribed safe-corner ratio for a circular corner of radius R: 1 - sqrt(2) / 2 ≈ 0.2929.
        /// Shifting corner UI inward by R * factor keeps rectangular controls clear of the rounded screen edge.
        /// </summary>
        public const float DefaultSafeInsetFactor = 0.29289322f;
        private const float RadiusEpsilon = 0.5f;

        public float TopLeft { get; }
        public float TopRight { get; }
        public float BottomLeft { get; }
        public float BottomRight { get; }

        public static UIRoundedCornerInsets None => default;

        public bool HasRoundedCorners =>
            TopLeft > RadiusEpsilon ||
            TopRight > RadiusEpsilon ||
            BottomLeft > RadiusEpsilon ||
            BottomRight > RadiusEpsilon;

        public float MaxRadius =>
            Mathf.Max(Mathf.Max(TopLeft, TopRight), Mathf.Max(BottomLeft, BottomRight));

        public UIRoundedCornerInsets(float topLeft, float topRight, float bottomLeft, float bottomRight)
        {
            TopLeft = SanitizeRadius(topLeft);
            TopRight = SanitizeRadius(topRight);
            BottomLeft = SanitizeRadius(bottomLeft);
            BottomRight = SanitizeRadius(bottomRight);
        }

        public static UIRoundedCornerInsets Uniform(float radiusPixels)
        {
            float r = SanitizeRadius(radiusPixels);
            return new UIRoundedCornerInsets(r, r, r, r);
        }

        /// <summary>
        /// Computes the conservative union of <paramref name="baseSafeArea"/> and the safe rectangle
        /// clear of all 4 rounded screen corners. Never expands beyond <paramref name="baseSafeArea"/>.
        /// </summary>
        public static Rect ApplyToSafeArea(
            int width,
            int height,
            Rect baseSafeArea,
            UIRoundedCornerInsets corners,
            float insetFactor = DefaultSafeInsetFactor)
        {
            if (!corners.HasRoundedCorners || width <= 0 || height <= 0)
            {
                return baseSafeArea;
            }

            float factor = Mathf.Clamp01(insetFactor);
            if (factor <= 0f)
            {
                return baseSafeArea;
            }

            float leftInset = Mathf.Max(corners.TopLeft, corners.BottomLeft) * factor;
            float rightInset = Mathf.Max(corners.TopRight, corners.BottomRight) * factor;
            float bottomInset = Mathf.Max(corners.BottomLeft, corners.BottomRight) * factor;
            float topInset = Mathf.Max(corners.TopLeft, corners.TopRight) * factor;

            float xMin = Mathf.Max(baseSafeArea.xMin, leftInset);
            float yMin = Mathf.Max(baseSafeArea.yMin, bottomInset);
            float xMax = Mathf.Min(baseSafeArea.xMax, width - rightInset);
            float yMax = Mathf.Min(baseSafeArea.yMax, height - topInset);

            if (xMax <= xMin || yMax <= yMin)
            {
                return baseSafeArea;
            }

            return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
        }

        /// <summary>
        /// Appends screen-space corner exclusion squares for each corner with radius > 0.5px.
        /// Coordinates use Unity bottom-left screen space.
        /// </summary>
        public void AppendCornerExclusionRects(
            int width,
            int height,
            IList<Rect> destination,
            float insetFactor = DefaultSafeInsetFactor)
        {
            if (destination == null || !HasRoundedCorners || width <= 0 || height <= 0)
            {
                return;
            }

            float factor = Mathf.Clamp01(insetFactor);
            if (factor <= 0f)
            {
                return;
            }

            if (TopLeft > RadiusEpsilon)
            {
                float d = TopLeft * factor;
                destination.Add(new Rect(0f, Mathf.Max(0f, height - d), Mathf.Min(width, d), Mathf.Min(height, d)));
            }

            if (TopRight > RadiusEpsilon)
            {
                float d = TopRight * factor;
                destination.Add(new Rect(Mathf.Max(0f, width - d), Mathf.Max(0f, height - d), Mathf.Min(width, d), Mathf.Min(height, d)));
            }

            if (BottomLeft > RadiusEpsilon)
            {
                float d = BottomLeft * factor;
                destination.Add(new Rect(0f, 0f, Mathf.Min(width, d), Mathf.Min(height, d)));
            }

            if (BottomRight > RadiusEpsilon)
            {
                float d = BottomRight * factor;
                destination.Add(new Rect(Mathf.Max(0f, width - d), 0f, Mathf.Min(width, d), Mathf.Min(height, d)));
            }
        }

        public bool Equals(UIRoundedCornerInsets other)
        {
            return Mathf.Approximately(TopLeft, other.TopLeft) &&
                   Mathf.Approximately(TopRight, other.TopRight) &&
                   Mathf.Approximately(BottomLeft, other.BottomLeft) &&
                   Mathf.Approximately(BottomRight, other.BottomRight);
        }

        public override bool Equals(object obj) => obj is UIRoundedCornerInsets other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = TopLeft.GetHashCode();
                hash = (hash * 397) ^ TopRight.GetHashCode();
                hash = (hash * 397) ^ BottomLeft.GetHashCode();
                hash = (hash * 397) ^ BottomRight.GetHashCode();
                return hash;
            }
        }

        public static bool operator ==(UIRoundedCornerInsets left, UIRoundedCornerInsets right) => left.Equals(right);
        public static bool operator !=(UIRoundedCornerInsets left, UIRoundedCornerInsets right) => !left.Equals(right);

        private static float SanitizeRadius(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value <= 0f)
            {
                return 0f;
            }

            return value;
        }
    }

    /// <summary>
    /// Runtime display geometry consumed by UI adaptation features.
    /// Coordinates use Unity screen-pixel space with a bottom-left origin.
    /// </summary>
    public readonly struct UIDisplayGeometry
    {
        private const float GeometryEpsilon = 0.5f;
        private static readonly Rect[] EmptyCutouts = Array.Empty<Rect>();
        private readonly Rect[] _cutouts;

        public int Width { get; }
        public int Height { get; }
        public Rect SafeArea { get; }
        /// <summary>
        /// True when the platform/provider supplied a usable Safe Area. When false, SafeArea is
        /// normalized to the full screen so consumers never receive a zero/negative layout rect.
        /// </summary>
        public bool SafeAreaDataValid { get; }
        /// <summary>
        /// Effective rounded-corner radii (in screen pixels) resolved from OS insets or profile fallback.
        /// </summary>
        public UIRoundedCornerInsets RoundedCorners { get; }
        public bool HasRoundedCorners => RoundedCorners.HasRoundedCorners;
        public Rect FullScreenRect => new Rect(0f, 0f, Width, Height);
        public IReadOnlyList<Rect> Cutouts => _cutouts ?? EmptyCutouts;
        public int CutoutCount => _cutouts?.Length ?? 0;
        public bool HasCutouts => CutoutCount > 0;
        public bool HasSafeAreaInsets =>
            SafeAreaDataValid &&
            (Mathf.Abs(SafeArea.xMin) > GeometryEpsilon ||
             Mathf.Abs(SafeArea.yMin) > GeometryEpsilon ||
             Mathf.Abs(SafeArea.xMax - Width) > GeometryEpsilon ||
             Mathf.Abs(SafeArea.yMax - Height) > GeometryEpsilon);

        public UIDisplayGeometry(int width, int height, Rect safeArea, Rect[] cutouts)
            : this(width, height, safeArea, cutouts, true, UIRoundedCornerInsets.None)
        {
        }

        public UIDisplayGeometry(
            int width,
            int height,
            Rect safeArea,
            Rect[] cutouts,
            bool safeAreaDataValid)
            : this(width, height, safeArea, cutouts, safeAreaDataValid, UIRoundedCornerInsets.None)
        {
        }

        public UIDisplayGeometry(
            int width,
            int height,
            Rect safeArea,
            Rect[] cutouts,
            bool safeAreaDataValid,
            UIRoundedCornerInsets roundedCorners)
        {
            Width = Mathf.Max(1, width);
            Height = Mathf.Max(1, height);
            SafeArea = safeArea;
            SafeAreaDataValid = safeAreaDataValid;
            _cutouts = cutouts ?? EmptyCutouts;
            RoundedCorners = roundedCorners;
        }

        public Rect GetCutout(int index)
        {
            if (_cutouts == null || index < 0 || index >= _cutouts.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            return _cutouts[index];
        }
    }
}
