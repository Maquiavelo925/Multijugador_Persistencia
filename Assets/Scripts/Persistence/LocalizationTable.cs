using System;
using System.Collections.Generic;
using UnityEngine;

namespace QuizPersistence
{
    /// <summary>
    /// Tabla de traducciones ES/EN editable desde el Inspector (Assets/Resources/Localization.asset).
    /// "texts": textos de la interfaz por clave. "serverMessages": errores que devuelve la API en español.
    /// </summary>
    public class LocalizationTable : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            public string key;
            [TextArea(1, 4)] public string es;
            [TextArea(1, 4)] public string en;
        }

        [Serializable]
        public class ServerMessage
        {
            [Tooltip("Comienzo del mensaje en español tal como lo envía la API")]
            [TextArea(1, 3)] public string es;
            [TextArea(1, 3)] public string en;
        }

        public List<Entry> texts = new List<Entry>();
        public List<ServerMessage> serverMessages = new List<ServerMessage>();
    }
}
