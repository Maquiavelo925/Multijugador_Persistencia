using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace QuizPersistence
{

    public class ApiClient
    {
        readonly string _baseUrl;
        readonly int _timeoutSeconds;

        public string Token { get; set; }

        public ApiClient(string baseUrl, int timeoutSeconds = 10)
        {
            _baseUrl = baseUrl.TrimEnd('/');
            _timeoutSeconds = timeoutSeconds;
        }

        public IEnumerator Get<TRes>(string path, Action<ApiResult<TRes>> done)
            => Send("GET", path, null, done);

        public IEnumerator Post<TReq, TRes>(string path, TReq body, Action<ApiResult<TRes>> done)
            => Send("POST", path, JsonUtility.ToJson(body), done);

        public IEnumerator Put<TReq, TRes>(string path, TReq body, Action<ApiResult<TRes>> done)
            => Send("PUT", path, JsonUtility.ToJson(body), done);

        IEnumerator Send<TRes>(string method, string path, string json, Action<ApiResult<TRes>> done)
        {
            using (var req = new UnityWebRequest(_baseUrl + path, method))
            {
                if (json != null)
                {
                    req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                    req.SetRequestHeader("Content-Type", "application/json");
                }
                req.downloadHandler = new DownloadHandlerBuffer();
                req.timeout = _timeoutSeconds;
                if (!string.IsNullOrEmpty(Token))
                    req.SetRequestHeader("Authorization", "Bearer " + Token);

                yield return req.SendWebRequest();

                var result = new ApiResult<TRes> { Status = req.responseCode };
                string text = req.downloadHandler != null ? req.downloadHandler.text : null;

                if (req.result == UnityWebRequest.Result.ConnectionError)
                {
                    result.Status = 0;
                    result.Error = Localization.T("net.error", _baseUrl);
                }
                else if (req.result == UnityWebRequest.Result.Success)
                {
                    try
                    {
                        result.Data = JsonUtility.FromJson<TRes>(text);
                        result.Ok = true;
                    }
                    catch (Exception e)
                    {
                        result.Error = "Respuesta del servidor no válida";
                        Debug.LogWarning($"[ApiClient] JSON inválido en {path}: {e.Message}\n{text}");
                    }
                }
                else
                {
                    result.Error = Localization.Server(ExtractError(text)) ?? $"Error ({req.responseCode})";
                }

                if (!result.Ok)
                    Debug.Log($"[ApiClient] {method} {path} -> {result.Status}: {result.Error}");
                done?.Invoke(result);
            }
        }

        static string ExtractError(string body)
        {
            if (string.IsNullOrEmpty(body)) return null;
            try { return JsonUtility.FromJson<ErrorResponse>(body)?.error; }
            catch { return null; }
        }
    }
}
