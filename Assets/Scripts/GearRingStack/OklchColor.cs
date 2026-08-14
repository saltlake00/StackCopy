using UnityEngine;

// OKLCH(명도 L, 채도 C, 색상각 H)를 Unity sRGB Color로 변환한다.
// OKLCH는 지각적으로 균일한 색공간이라 같은 라이트니스/크로마를 유지한 채 색상각만 돌리면
// 층마다 자연스럽게 이어지는 그라데이션을 만들기 쉽다 (RGB 보간보다 탁해지지 않음).
public static class OklchColor
{
    public static Color ToColor(float lightness, float chroma, float hueDegrees, float alpha = 1f)
    {
        float hueRad = hueDegrees * Mathf.Deg2Rad;
        float a = chroma * Mathf.Cos(hueRad);
        float b = chroma * Mathf.Sin(hueRad);

        float l_ = lightness + 0.3963377774f * a + 0.2158037573f * b;
        float m_ = lightness - 0.1055613458f * a - 0.0638541728f * b;
        float s_ = lightness - 0.0894841775f * a - 1.2914855480f * b;

        float l = l_ * l_ * l_;
        float m = m_ * m_ * m_;
        float s = s_ * s_ * s_;

        float r = 4.0767416621f * l - 3.3077115913f * m + 0.2309699292f * s;
        float g = -1.2684380046f * l + 2.6097574011f * m - 0.3413193965f * s;
        float bl = -0.0041960863f * l - 0.7034186147f * m + 1.7076147010f * s;

        return new Color(LinearToSrgb(r), LinearToSrgb(g), LinearToSrgb(bl), alpha);
    }

    static float LinearToSrgb(float c)
    {
        c = Mathf.Clamp01(c);
        return c <= 0.0031308f ? 12.92f * c : 1.055f * Mathf.Pow(c, 1f / 2.4f) - 0.055f;
    }
}
