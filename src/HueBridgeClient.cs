using System;
using System.Net.Http;
using System.Threading.Tasks;
using Newtonsoft.Json;
using System.Text;
using System.Collections.Generic;

namespace PhilipsHueAPI_V2
{
    public class HueBridgeClient
    {
        public event Action<HueLight> OnLightUpdated;
        public event Action<HueLight> OnGroupUpdated;
        public event Action<bool, string> OnStatusChanged;
        private readonly HttpClient _httpClient;
        private readonly string _bridgeIp;

        // Added 'string apiKey' so the wrapper can pass the NVRAM key in
        public HueBridgeClient(string bridgeIp, string apiKey)
        {
            _bridgeIp = bridgeIp;

            // Bypass the self-signed certificate warning for the local bridge
            HttpClientHandler handler = new HttpClientHandler
            {
                ServerCertificateCustomValidationCallback = (message, cert, chain, errors) => true
            };

            _httpClient = new HttpClient(handler);

            // The v2 API strictly requires the key in this header
            _httpClient.DefaultRequestHeaders.Add("hue-application-key", apiKey);
        }

        // Fetch and deserialize the lights
        public async Task<HueLightsResponse> GetLightsAsync()
        {
            string url = $"https://{_bridgeIp}/clip/v2/resource/light";

            try
            {
                // Send the GET request (non-blocking)
                HttpResponseMessage response = await _httpClient.GetAsync(url);
                response.EnsureSuccessStatusCode();

                // Read the raw JSON string
                string jsonResponse = await response.Content.ReadAsStringAsync();

                // Instantly map the JSON wall of text into our clean C# classes
                var lightsData = JsonConvert.DeserializeObject<HueLightsResponse>(jsonResponse);

                return lightsData;
            }
            catch (Exception)
            {
                // Ideally log this to the Crestron Error Log
                // CrestronConsole.PrintLine($"Hue API Error: {ex.Message}");
                return null;
            }
        }

        public async Task<bool> SetLightPowerAsync(string id, bool turnOn)
        {
            string url = $"https://{_bridgeIp}/clip/v2/resource/light/{id}";

            // The v2 API expects this exact nested JSON structure to change power state
            string jsonBody = $"{{\"on\": {{\"on\": {(turnOn ? "true" : "false")}}}}}";
            StringContent content = new StringContent(jsonBody, Encoding.UTF8, "application/json");

            try
            {
                HttpResponseMessage response = await _httpClient.PutAsync(url, content);
                return response.IsSuccessStatusCode;
            }
            catch
            {
                return false;
            }
        }

        public async Task StartEventStreamAsync()
        {
            string url = $"https://{_bridgeIp}/eventstream/clip/v2";

            while (true)
            {
                try
                {
                    var request = new HttpRequestMessage(HttpMethod.Get, url);
                    request.Headers.Add("Accept", "text/event-stream");

                    var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
                    response.EnsureSuccessStatusCode();

                    // Stream connected successfully!
                    OnStatusChanged?.Invoke(true, "Connected to Hue Bridge");

                    using (var stream = await response.Content.ReadAsStreamAsync())
                    using (var reader = new System.IO.StreamReader(stream))
                    {
                        while (!reader.EndOfStream)
                        {
                            string line = await reader.ReadLineAsync();
                            if (!string.IsNullOrWhiteSpace(line) && line.StartsWith("data: "))
                            {
                                string json = line.Substring(6);
                                var events = JsonConvert.DeserializeObject<List<HueEventMessage>>(json);
                                if (events != null)
                                {
                                    foreach (var evt in events)
                                    {
                                        if (evt.Data != null)
                                        {
                                            foreach (var item in evt.Data)
                                            {
                                                if (item.Id != null)
                                                {
                                                    if (item.Type == "light") OnLightUpdated?.Invoke(item);
                                                    else if (item.Type == "grouped_light") OnGroupUpdated?.Invoke(item);
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    // Stream dropped or failed to connect
                    OnStatusChanged?.Invoke(false, "Disconnected: " + ex.Message);
                    await Task.Delay(5000); // Wait 5s before reconnecting
                }
            }
        }

        public async Task<HueRoomResponse> GetRoomsAsync()
        {
            string url = $"https://{_bridgeIp}/clip/v2/resource/room";
            try
            {
                HttpResponseMessage response = await _httpClient.GetAsync(url);
                response.EnsureSuccessStatusCode();
                string jsonResponse = await response.Content.ReadAsStringAsync();
                return JsonConvert.DeserializeObject<HueRoomResponse>(jsonResponse);
            }
            catch { return null; }
        }

        public async Task<HueRoomResponse> GetZonesAsync()
        {
            string url = $"https://{_bridgeIp}/clip/v2/resource/zone";
            try
            {
                HttpResponseMessage response = await _httpClient.GetAsync(url);
                response.EnsureSuccessStatusCode();
                string jsonResponse = await response.Content.ReadAsStringAsync();
                return JsonConvert.DeserializeObject<HueRoomResponse>(jsonResponse);
            }
            catch { return null; }
        }

        public async Task<HueGroupedLightResponse> GetGroupedLightsAsync()
        {
            string url = $"https://{_bridgeIp}/clip/v2/resource/grouped_light";
            try
            {
                var response = await _httpClient.GetAsync(url);
                response.EnsureSuccessStatusCode();
                return JsonConvert.DeserializeObject<HueGroupedLightResponse>(await response.Content.ReadAsStringAsync());
            }
            catch { return null; }
        }

        // CRITICAL: The ID passed here must be the "grouped_light" UUID, not the Room UUID
        public async Task<bool> SetGroupPowerAsync(string groupedLightId, bool turnOn)
        {
            string url = $"https://{_bridgeIp}/clip/v2/resource/grouped_light/{groupedLightId}";
            string jsonBody = $"{{\"on\": {{\"on\": {(turnOn ? "true" : "false")}}}}}";
            StringContent content = new StringContent(jsonBody, Encoding.UTF8, "application/json");

            try { return (await _httpClient.PutAsync(url, content)).IsSuccessStatusCode; }
            catch { return false; }
        }

        public async Task<HueSceneResponse> GetScenesAsync()
        {
            string url = $"https://{_bridgeIp}/clip/v2/resource/scene";
            try
            {
                HttpResponseMessage response = await _httpClient.GetAsync(url);
                response.EnsureSuccessStatusCode();
                string jsonResponse = await response.Content.ReadAsStringAsync();
                return JsonConvert.DeserializeObject<HueSceneResponse>(jsonResponse);
            }
            catch { return null; }
        }

        public async Task<HueSceneResponse> GetSmartScenesAsync()
        {
            string url = $"https://{_bridgeIp}/clip/v2/resource/smart_scene";
            try
            {
                HttpResponseMessage response = await _httpClient.GetAsync(url);
                response.EnsureSuccessStatusCode();
                string jsonResponse = await response.Content.ReadAsStringAsync();
                return JsonConvert.DeserializeObject<HueSceneResponse>(jsonResponse);
            }
            catch { return null; }
        }

        // Recalls a standard Scene
        public async Task<bool> RecallSceneAsync(string sceneId)
        {
            string url = $"https://{_bridgeIp}/clip/v2/resource/scene/{sceneId}";

            // Note the Hue API quirk: standard scenes use "active"
            string jsonBody = "{\"recall\": {\"action\": \"active\"}}";
            var content = new StringContent(jsonBody, System.Text.Encoding.UTF8, "application/json");

            try { return (await _httpClient.PutAsync(url, content)).IsSuccessStatusCode; }
            catch { return false; }
        }

        // Recalls a Smart Scene
        public async Task<bool> RecallSmartSceneAsync(string smartSceneId)
        {
            string url = $"https://{_bridgeIp}/clip/v2/resource/smart_scene/{smartSceneId}";

            // Note the Hue API quirk: smart scenes use "activate"
            string jsonBody = "{\"recall\": {\"action\": \"activate\"}}";
            var content = new StringContent(jsonBody, System.Text.Encoding.UTF8, "application/json");

            try { return (await _httpClient.PutAsync(url, content)).IsSuccessStatusCode; }
            catch { return false; }
        }
    }
}