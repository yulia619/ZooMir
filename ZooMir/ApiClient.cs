using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;

namespace ZooMir
{
    public static class ApiClient
    {
        private static readonly HttpClient Client = new HttpClient
        {
            BaseAddress = new Uri("https://localhost:7180/"),
            Timeout = TimeSpan.FromSeconds(60)
        };

        public static async Task<T> GetAsync<T>(string path)
        {
            return await SendAsync<T>(HttpMethod.Get, path, null);
        }

        public static async Task<T> PostAsync<T>(string path, object data)
        {
            return await SendAsync<T>(HttpMethod.Post, path, data);
        }

        public static async Task<T> PutAsync<T>(string path, object data)
        {
            return await SendAsync<T>(HttpMethod.Put, path, data);
        }

        public static async Task DeleteAsync(string path)
        {
            await SendAsync<object>(HttpMethod.Delete, path, null);
        }

        private static async Task<T> SendAsync<T>(
            HttpMethod method, string path, object data)
        {
            using (HttpRequestMessage request =
                new HttpRequestMessage(method, path))
            {
                request.Headers.Accept.Add(
                    new MediaTypeWithQualityHeaderValue(
                        "application/json"));

                if (!string.IsNullOrWhiteSpace(Session.Token))
                {
                    request.Headers.Authorization =
                        new AuthenticationHeaderValue(
                            "Bearer", Session.Token);
                }

                if (data != null)
                {
                    string json = JsonConvert.SerializeObject(data);

                    request.Content = new StringContent(
                        json, Encoding.UTF8, "application/json");
                }

                using (HttpResponseMessage response =
                    await Client.SendAsync(request))
                {
                    string content =
                        await response.Content.ReadAsStringAsync();

                    if (!response.IsSuccessStatusCode)
                    {
                        string message = null;

                        try
                        {
                            JObject error = JObject.Parse(content);

                            message = (string)error["message"]
                                ?? (string)error["title"];
                        }
                        catch (JsonException)
                        {
                        }

                        if (string.IsNullOrWhiteSpace(message))
                        {
                            switch (response.StatusCode)
                            {
                                case HttpStatusCode.Unauthorized:
                                    message = "Необходима авторизация.";
                                    break;

                                case HttpStatusCode.Forbidden:
                                    message = "Недостаточно прав доступа.";
                                    break;

                                case HttpStatusCode.NotFound:
                                    message = "Запись не найдена.";
                                    break;

                                case HttpStatusCode.ServiceUnavailable:
                                    message = "Сервер временно недоступен.";
                                    break;

                                default:
                                    message = "Ошибка выполнения запроса.";
                                    break;
                            }
                        }

                        throw new InvalidOperationException(
                            message + " (HTTP " +
                            (int)response.StatusCode + ")");
                    }

                    if (string.IsNullOrWhiteSpace(content))
                        return default(T);

                    return JsonConvert.DeserializeObject<T>(content);
                }
            }
        }

        public static async Task<ApiLoginResponse> LoginAsync(
            string login, string password)
        {
            return await PostAsync<ApiLoginResponse>(
                "api/auth/login",
                new
                {
                    login = login,
                    password = password
                });
        }
    }

    public class ApiLoginResponse
    {
        public string Token { get; set; }
        public string TokenType { get; set; }
        public DateTime ExpiresAt { get; set; }
        public ApiUser User { get; set; }
    }

    public class ApiUser
    {
        public int UserID { get; set; }
        public string FullName { get; set; }
        public string Login { get; set; }
        public string RoleName { get; set; }
    }
}
