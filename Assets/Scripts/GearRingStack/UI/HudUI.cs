using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class HudUI : MonoBehaviour
{
    public Text layerText;
    public Text comboText;
    public CanvasGroup comboGroup;
    public Text guideButtonText;
    public Button guideToggleButton;

    Coroutine comboRoutine;

    public void SetLayer(int layer)
    {
        layerText.text = layer.ToString();
    }

    public void SetGuideButtonState(bool on)
    {
        guideButtonText.text = on ? "가이드 ON" : "가이드 OFF";
    }

    public void ShowCombo(bool perfect, int combo)
    {
        if (comboRoutine != null) StopCoroutine(comboRoutine);

        if (!perfect || combo <= 0)
        {
            comboGroup.alpha = 0f;
            return;
        }

        comboText.text = $"PERFECT x{combo}";
        comboRoutine = StartCoroutine(ComboPopRoutine());
    }

    IEnumerator ComboPopRoutine()
    {
        comboGroup.alpha = 1f;
        yield return new WaitForSeconds(1.0f);

        const float fadeDuration = 0.4f;
        float t = 0f;
        while (t < fadeDuration)
        {
            t += Time.deltaTime;
            comboGroup.alpha = 1f - t / fadeDuration;
            yield return null;
        }
        comboGroup.alpha = 0f;
    }
}
