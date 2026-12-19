using System;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace LostKingdom.Online
{
    public enum OnlineFailure { None, Network, Busy, Rejected, Conflict, NotFound, SessionExpired, Invalid }

    /// <summary>Result of an online operation: a failure kind for the code and a message for the player.</summary>
    public readonly struct OnlineResult
    {
        public readonly OnlineFailure Failure;
        public readonly string Message;
        public bool Ok => Failure == OnlineFailure.None;
        public OnlineResult(OnlineFailure failure, string message) { Failure = failure; Message = message; }
        public static readonly OnlineResult Success = new OnlineResult(OnlineFailure.None, "");
    }

    public readonly struct HttpReply
    {
        /// <summary>HTTP status, or 0 when the server could not be reached.</summary>
        public readonly long Status;
        public readonly object Body;
        public bool Ok => Status >= 200 && Status < 300;
        /// <summary>Google's error text: EMAIL_EXISTS for Authentication, a sentence for Firestore.</summary>
        public string Error => Json.Str(Body, "error", "message") ?? "";
        public string ErrorStatus => Json.Str(Body, "error", "status") ?? "";
        public HttpReply(long status, object body) { Status = status; Body = body; }
    }

    /// <summary>Asynchronous JSON requests over UnityWebRequest. Never blocks the main thread and works in WebGL.</summary>
    public static class OnlineHttp
    {
        public const int TimeoutSeconds = 15;

        public static Task<HttpReply> Post(string url, object body, string idToken = null) => Send(url, "POST", Json.Write(body), "application/json", idToken);
        public static Task<HttpReply> PostForm(string url, string form) => Send(url, "POST", form, "application/x-www-form-urlencoded", null);
        public static Task<HttpReply> Get(string url, string idToken = null) => Send(url, "GET", null, null, idToken);

        static async Task<HttpReply> Send(string url, string method, string body, string contentType, string idToken)
        {
            using (var request = new UnityWebRequest(url, method))
            {
                request.downloadHandler = new DownloadHandlerBuffer();
                request.timeout = TimeoutSeconds;
                if (body != null)
                {
                    request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
                    request.SetRequestHeader("Content-Type", contentType);
                }
                if (idToken != null) request.SetRequestHeader("Authorization", "Bearer " + idToken);
                try { await Awaitable.FromAsyncOperation(request.SendWebRequest()); }
                catch (InvalidOperationException) { NetworkStatusManager.Report(false); return new HttpReply(0, null); }

                bool reached = request.responseCode > 0 && request.result != UnityWebRequest.Result.ConnectionError;
                NetworkStatusManager.Report(reached);
                return reached ? new HttpReply(request.responseCode, Json.Parse(request.downloadHandler.text)) : new HttpReply(0, null);
            }
        }
    }
}
