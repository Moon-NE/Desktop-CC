using System;

using System.Globalization;

using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MintUnityFull
{
    internal static class CharacterChatReply
    {
        internal static bool UsesApi => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("OPENAI_API_KEY"));

        internal static Task<string> GenerateApi(string persona, JArray messages, CancellationToken token, Action searching, string model, string effort)
        {
            string key = Environment.GetEnvironmentVariable("OPENAI_API_KEY");
            if (string.IsNullOrWhiteSpace(key)) throw new InvalidOperationException("api-key");
            persona += " 用户设备当前时间 " + DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm zzz", CultureInfo.InvariantCulture) + "。按所问地点的日期理解相对时间。";
            return FromApi(key,persona,messages,token,searching,model,effort);
        }
        internal static JObject ApiBody(string persona, JArray messages, string model = "gpt-4.1-mini", string effort = "low")
        {
            var body = new JObject
            {
                ["model"] = model, ["instructions"] = persona,
                ["input"] = messages, ["store"] = false,
                ["tools"] = new JArray(new JObject { ["type"] = "web_search" })
            };
            if (model == "gpt-5-mini") body["reasoning"] = new JObject { ["effort"]=effort };
            return body;
        }

        internal static string ApiText(JObject result)
        {
            if ((string)result["status"] != "completed") throw new InvalidOperationException("unavailable");
            var content = (result["output"] as JArray ?? new JArray()).OfType<JObject>()
                .Where(item => (string)item["type"] == "message")
                .SelectMany(item => (item["content"] as JArray ?? new JArray()).OfType<JObject>());
            return string.Join("\n", content.Select(CharacterChatLinks.WithCitations).Where(t => !string.IsNullOrWhiteSpace(t)));
        }

        static async Task<string> FromApi(string key, string persona, JArray messages, CancellationToken token, Action searching, string model, string effort)
        {
            using (var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }))
            using (var req = new HttpRequestMessage(HttpMethod.Post, "https://api.openai.com/v1/responses"))
            {
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
                req.Content = new StringContent(ApiBody(persona, messages, model, effort).ToString(Formatting.None), Encoding.UTF8, "application/json");
                using (var response = await http.SendAsync(req, token).ConfigureAwait(false))
                {
                    if (!response.IsSuccessStatusCode)
                    {
                        int code = (int)response.StatusCode;
                        throw new InvalidOperationException(code == 401 || code == 403 ? "api-key" : code == 429 ? "limit" : "unavailable");
                    }
                    var result = JObject.Parse(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
                    if ((result["output"] as JArray)?.Any(item => (string)item["type"] == "web_search_call") == true) searching();
                    return ApiText(result);
                }
            }
        }

    }
}
