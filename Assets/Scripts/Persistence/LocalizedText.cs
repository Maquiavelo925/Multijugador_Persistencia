using UnityEngine;
using UnityEngine.UI;

namespace QuizPersistence
{
    [RequireComponent(typeof(Text))]
    public class LocalizedText : MonoBehaviour
    {
        [SerializeField] string key;

        void OnEnable()
        {
            Localization.LanguageChanged += Apply;
            Apply();
        }

        void OnDisable() => Localization.LanguageChanged -= Apply;

        void Apply()
        {
            if (!string.IsNullOrEmpty(key)) GetComponent<Text>().text = Localization.T(key);
        }
    }
}
