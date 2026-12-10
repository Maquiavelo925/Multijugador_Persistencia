using System;
using System.Collections.Generic;
using UnityEngine;

namespace QuizPersistence
{
    /// <summary>
    /// Acceso a las traducciones. Los textos están en el asset Assets/Resources/Localization.asset
    /// (se editan desde el Inspector). El idioma elegido se guarda en PlayerPrefs ("ui.language").
    /// </summary>
    public static class Localization
    {
        const string PrefKey = "ui.language";
        const string TableResource = "Localization";

        static string _language;
        static LocalizationTable _table;
        static Dictionary<string, LocalizationTable.Entry> _byKey;

        public static event Action LanguageChanged;

        public static string Language
        {
            get => _language ??= PlayerPrefs.GetString(PrefKey, "es");
            private set => _language = value;
        }

        static LocalizationTable Table
        {
            get
            {
                if (_table != null) return _table;
                _table = Resources.Load<LocalizationTable>(TableResource);
                _byKey = new Dictionary<string, LocalizationTable.Entry>();
                if (_table == null) { Debug.LogError("[Localization] Falta Assets/Resources/Localization.asset"); return null; }
                foreach (var e in _table.texts)
                    if (!string.IsNullOrEmpty(e.key)) _byKey[e.key] = e;
                return _table;
            }
        }

        public static string T(string key)
        {
            if (Table == null || !_byKey.TryGetValue(key, out var e)) return key;
            string s = Language == "en" ? e.en : e.es;
            return string.IsNullOrEmpty(s) ? key : s;
        }

        public static string T(string key, params object[] args) => string.Format(T(key), args);

        /// <summary>Traduce un mensaje de error de la API (que llega en español) si está en la tabla.</summary>
        public static string Server(string message)
        {
            if (Language != "en" || string.IsNullOrEmpty(message) || Table == null) return message;
            foreach (var m in _table.serverMessages)
                if (!string.IsNullOrEmpty(m.es) && message.StartsWith(m.es)) return m.en;
            return message;
        }

        public static void SetLanguage(string lang)
        {
            lang = lang == "en" ? "en" : "es";
            if (lang == Language) return;
            Language = lang;
            PlayerPrefs.SetString(PrefKey, lang);
            PlayerPrefs.Save();
            LanguageChanged?.Invoke();
        }
    }
}
