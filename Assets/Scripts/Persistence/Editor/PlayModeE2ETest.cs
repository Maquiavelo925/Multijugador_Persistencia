using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace QuizPersistence.EditorTools
{
    public static class PlayModeE2ETest
    {
        static int _step;
        static double _t0;
        static string _user;
        static int _failures;

        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Persistencia.unity");
            PlayerPrefs.DeleteKey("session.token");
            PlayerPrefs.DeleteKey("session.lastUsername");
            PlayerPrefs.DeleteKey("ui.language");
            // Sin recarga de dominio al entrar en Play: así esta clase conserva su estado entre pasos.
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;

            _user = "e2e_" + DateTime.Now.ToString("HHmmss");
            _step = 0; _failures = 0; _t0 = EditorApplication.timeSinceStartup;
            EditorApplication.update += Tick;
            EditorApplication.isPlaying = true;
            Log($"Inicio. Usuario de prueba: {_user}");
        }

        static void Tick()
        {
            double t = EditorApplication.timeSinceStartup - _t0;
            var ui = UnityEngine.Object.FindObjectOfType<PersistenceDemoUI>();

            switch (_step)
            {
                case 0: // Play arrancado, pantalla de login visible
                    if (EditorApplication.isPlaying && ui != null && t > 2)
                    {
                        Check(Get<GameObject>(ui, "authPanel").activeSelf, "1ª sesión: se muestra la pantalla de acceso");
                        ui.ToggleMode();
                        Get<InputField>(ui, "usernameInput").text = _user;
                        Get<InputField>(ui, "emailInput").text = _user + "@test.com";
                        Get<InputField>(ui, "passwordInput").text = "clave1234";
                        ui.OnSubmit();
                        Next();
                    }
                    break;
                case 1: // espera al perfil tras el registro
                    if (Get<GameObject>(ui, "profilePanel").activeSelf)
                    {
                        Check(Get<Text>(ui, "welcomeText").text.Contains(_user), "registro desde la UI → perfil cargado");
                        ui.OnLanguageChanged(1); // English
                        Next();
                    }
                    else Timeout(t, 15, "registro: " + Get<Text>(ui, "authMessage").text);
                    break;
                case 2: // el cambio de idioma se aplica y se guarda en la nube
                    if (Get<Text>(ui, "profileMessage").text == "Profile saved to the cloud")
                    {
                        Check(Get<Text>(ui, "welcomeText").text.StartsWith("Hello"), "idioma cambiado a inglés al momento");
                        Check(GameObject.Find("Canvas/ProfilePanel/VolumeLabel").GetComponent<Text>().text == "Volume", "textos fijos de la escena traducidos");
                        ui.OnPlayMatch();
                        Next();
                    }
                    else Timeout(t, 15, "guardar idioma: " + Get<Text>(ui, "profileMessage").text);
                    break;
                case 3: // espera a que la partida aparezca en el historial
                    if (Get<Text>(ui, "historyText").text.Contains("pts"))
                    {
                        Check(Get<Text>(ui, "statsText").text.Contains("Matches 1"), "partida guardada y estadísticas actualizadas");
                        EditorApplication.isPlaying = false; // "cerrar el juego"
                        Next();
                    }
                    else Timeout(t, 15, "partida");
                    break;
                case 4: // fuera de Play → volver a entrar ("reabrir el juego")
                    if (!EditorApplication.isPlaying && t > 1) { EditorApplication.isPlaying = true; Next(); }
                    break;
                case 5: // debe entrar solo con el token de PlayerPrefs
                    if (EditorApplication.isPlaying && ui != null && Get<GameObject>(ui, "profilePanel").activeSelf)
                    {
                        Check(Get<Text>(ui, "statsText").text.Contains("Matches 1"), "tras reiniciar: auto-login con los mismos datos");
                        Check(Get<Text>(ui, "welcomeText").text.StartsWith("Hello"), "tras reiniciar: se mantiene el idioma guardado");
                        Check(!Get<GameObject>(ui, "authPanel").activeSelf, "tras reiniciar: no pide contraseña");
                        ui.OnLogout();
                        Next();
                    }
                    else Timeout(t, 15, "auto-login");
                    break;
                case 6:
                    Finish();
                    break;
            }
        }

        static void Next() { _step++; _t0 = EditorApplication.timeSinceStartup; }

        static void Timeout(double t, double max, string what)
        {
            if (t < max) return;
            Check(false, "tiempo agotado esperando: " + what);
            Finish();
        }

        static void Finish()
        {
            EditorApplication.update -= Tick;
            EditorApplication.isPlaying = false;
            // Limpieza: que la próxima vez que pulses Play no entre como el usuario de prueba.
            PlayerPrefs.DeleteKey("session.token");
            PlayerPrefs.DeleteKey("session.lastUsername");
            PlayerPrefs.DeleteKey("ui.language");
            PlayerPrefs.Save();
            var cache = Path.Combine(Application.persistentDataPath, "last_session.json");
            if (File.Exists(cache)) File.Delete(cache);
            EditorSettings.enterPlayModeOptionsEnabled = false;

            Log(_failures == 0 ? "TODAS LAS PRUEBAS OK" : $"{_failures} FALLO(S)");
            if (Application.isBatchMode) EditorApplication.Exit(_failures == 0 ? 0 : 1);
        }

        static void Check(bool ok, string what)
        {
            if (!ok) _failures++;
            Log((ok ? "OK   " : "FAIL ") + what);
        }

        static void Log(string s) => Debug.Log("[E2E] " + s);

        static T Get<T>(object o, string field) where T : class =>
            o.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(o) as T;
    }
}
