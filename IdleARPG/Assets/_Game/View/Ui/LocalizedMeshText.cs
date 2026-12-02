using UnityEngine;

namespace Lanternkeeper.View
{
    public sealed class LocalizedMeshText : MonoBehaviour
    {
        TextMesh meshText;
        Font originalFont;
        MeshRenderer meshRenderer;
        string source;

        public void Set(TextMesh target, string value)
        {
            if (!meshText)
            {
                meshText = target;
                originalFont = target.font;
                meshRenderer = target.GetComponent<MeshRenderer>();
            }
            if (source == value) return;
            source = value;
            Refresh();
        }

        void OnEnable()
        {
            GameLanguage.Changed += Refresh;
            Refresh();
        }

        void OnDisable() => GameLanguage.Changed -= Refresh;

        void Refresh()
        {
            if (!meshText) return;
            var font = GameLanguage.DisplayFont(originalFont);
            if (meshText.font != font)
            {
                meshText.font = font;
                meshRenderer.sharedMaterial = font.material;
            }
            meshText.text = GameLanguage.Display(source);
        }
    }

    static class MeshTextLocalization
    {
        public static void SetLocalizedText(this TextMesh target, string source)
        {
            if (!target.TryGetComponent<LocalizedMeshText>(out var label))
                label = target.gameObject.AddComponent<LocalizedMeshText>();
            label.Set(target, source);

        }
    }
}
