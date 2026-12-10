using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace QuizPersistence.EditorTools
{
    public static class UiPreviewCapture
    {
        public static void Capture()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Persistencia.unity");
            var canvas = Object.FindObjectOfType<Canvas>();
            var cam = Camera.main;
            var auth = GameObject.Find("Canvas/AuthPanel");
            var profile = canvas.transform.Find("ProfilePanel").gameObject;
            var email = auth.transform.Find("EmailInput").gameObject;

            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 1;
            Directory.CreateDirectory("Captures");

            auth.SetActive(true); profile.SetActive(false); email.SetActive(false);
            Shot(cam, "Captures/ui_login.png");
            email.SetActive(true);
            Shot(cam, "Captures/ui_registro.png");
            auth.SetActive(false); profile.SetActive(true);
            Shot(cam, "Captures/ui_perfil.png");

            // No se guarda nada: se recarga la escena original.
            EditorSceneManager.OpenScene("Assets/Scenes/Persistencia.unity");
            Debug.Log("[Preview] Capturas en " + Path.GetFullPath("Captures"));
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        static void Shot(Camera cam, string path)
        {
            const int w = 1280, h = 720;
            Canvas.ForceUpdateCanvases();
            foreach (var g in Object.FindObjectsOfType<LayoutGroup>())
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)g.transform);
            Canvas.ForceUpdateCanvases();

            var rt = new RenderTexture(w, h, 24);
            cam.targetTexture = rt;
            cam.aspect = (float)w / h;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            cam.targetTexture = null;
            RenderTexture.active = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
        }
    }
}
