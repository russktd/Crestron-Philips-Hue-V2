using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Crestron.SimplSharp;

namespace PhilipsHueAPI_V2
{
    public delegate void RoomSceneUpdateDelegate(ushort index, SimplSharpString sceneName);
    public delegate void RoomPowerUpdateDelegate(ushort isOn);
    public delegate void StatusUpdateDelegate(ushort isConnected, SimplSharpString message);
    public delegate void PairingStatusDelegate(ushort isRegistered, ushort buttonNotPressed, SimplSharpString message);
    public delegate void LightPowerUpdateDelegate(ushort isOn);

    public class HueBridgeWrapper
    {
        public static HueBridgeWrapper Instance { get; private set; }
        public StatusUpdateDelegate OnStatusUpdated { get; set; }
        public PairingStatusDelegate OnPairingStatus { get; set; }

        private HueBridgeClient _client;
        private const string ApiKeyFilePath = @"/nvram/HueApiKey.txt";
        private string _bridgeIp;

        private readonly object _roomLock = new object();

        // Room Dictionaries
        private readonly Dictionary<string, HueRoomModuleWrapper> _registeredRooms
            = new Dictionary<string, HueRoomModuleWrapper>(StringComparer.OrdinalIgnoreCase);

        private readonly Dictionary<string, List<KeyValuePair<string, string>>> _roomScenesMap
            = new Dictionary<string, List<KeyValuePair<string, string>>>(StringComparer.OrdinalIgnoreCase);

        private readonly Dictionary<string, string> _roomGroupMap
            = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        // Light Dictionaries
        private readonly Dictionary<string, HueLightModuleWrapper> _registeredLights
            = new Dictionary<string, HueLightModuleWrapper>(StringComparer.OrdinalIgnoreCase);

        private readonly Dictionary<string, string> _lightIdMap
            = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public HueBridgeWrapper()
        {
            Instance = this;
        }

        public void Initialize(string bridgeIp)
        {
            _bridgeIp = bridgeIp;
            Instance = this;

            if (System.IO.File.Exists(ApiKeyFilePath))
            {
                string storedKey = System.IO.File.ReadAllText(ApiKeyFilePath).Trim();
                if (OnPairingStatus != null) OnPairingStatus(1, 0, "Registered");

                StartBridgeClient(storedKey);
            }
            else
            {
                if (OnPairingStatus != null) OnPairingStatus(0, 0, "Not Registered");
                SendStatus(false, "Requires Pairing");
            }
        }

        private void StartBridgeClient(string apiKey)
        {
            _client = new HueBridgeClient(_bridgeIp, apiKey);
            _client.OnGroupUpdated += HandleGroupLiveUpdate;
            _client.OnLightUpdated += HandleLightLiveUpdate;

            _client.OnStatusChanged += (isConnected, message) => SendStatus(isConnected, message);

            SendStatus(false, "Connecting to Bridge...");
            Task.Run(() => _client.StartEventStreamAsync());
        }

        public void PairBridge()
        {
            Task.Run(async () =>
            {
                try
                {
                    var handler = new System.Net.Http.HttpClientHandler();
                    handler.ServerCertificateCustomValidationCallback = (sender, cert, chain, sslPolicyErrors) => true;

                    using (var httpClient = new System.Net.Http.HttpClient(handler))
                    {
                        string url = $"https://{_bridgeIp}/api";
                        string payload = "{\"devicetype\": \"crestron_system#4series\"}";
                        var content = new System.Net.Http.StringContent(payload, System.Text.Encoding.UTF8, "application/json");

                        var response = await httpClient.PostAsync(url, content);
                        string json = await response.Content.ReadAsStringAsync();

                        if (json.Contains("link button not pressed"))
                        {
                            if (OnPairingStatus != null) OnPairingStatus(0, 1, "Push Link Button on Bridge!");
                        }
                        else if (json.Contains("username"))
                        {
                            int startIndex = json.IndexOf("\"username\":\"") + 12;
                            string newKey = json.Substring(startIndex, json.IndexOf("\"", startIndex) - startIndex);

                            System.IO.File.WriteAllText(ApiKeyFilePath, newKey);

                            if (OnPairingStatus != null) OnPairingStatus(1, 0, "Pairing Successful!");

                            StartBridgeClient(newKey);
                            FetchAll();
                        }
                    }
                }
                catch (Exception ex)
                {
                    if (OnPairingStatus != null) OnPairingStatus(0, 0, "Pairing Error: " + ex.Message);
                }
            });
        }

        public void RegisterRoom(string roomName, HueRoomModuleWrapper roomModule)
        {
            if (string.IsNullOrEmpty(roomName) || roomModule == null) return;
            string cleanRoom = roomName.Trim();

            lock (_roomLock)
            {
                _registeredRooms[cleanRoom] = roomModule;
            }

            PushScenesToRoom(cleanRoom);
        }

        public void RegisterLight(string lightName, HueLightModuleWrapper lightModule)
        {
            if (string.IsNullOrEmpty(lightName) || lightModule == null) return;
            string cleanName = lightName.Trim();

            lock (_roomLock)
            {
                _registeredLights[cleanName] = lightModule;
            }
        }

        public void SendStatus(bool isConnected, string message)
        {
            if (OnStatusUpdated != null)
            {
                OnStatusUpdated((ushort)(isConnected ? 1 : 0), (SimplSharpString)message);
            }
        }

        public void FetchAll()
        {
            Task.Run(async () =>
            {
                if (_client == null) return;

                // 1. Map Rooms & Zones to GroupedLight IDs
                var groupDict = new Dictionary<string, string>();
                _roomGroupMap.Clear();

                var rooms = await _client.GetRoomsAsync();
                if (rooms != null && rooms.Data != null)
                {
                    foreach (var r in rooms.Data)
                    {
                        if (r.Id == null) continue;
                        string name = r.Metadata?.Name ?? "Unknown Room";
                        string glId = r.Services?.FirstOrDefault(s => s.ResourceType == "grouped_light")?.ResourceId;
                        if (!string.IsNullOrEmpty(glId))
                        {
                            groupDict[r.Id] = name;
                            _roomGroupMap[name] = glId;
                        }
                    }
                }

                var zones = await _client.GetZonesAsync();
                if (zones != null && zones.Data != null)
                {
                    foreach (var z in zones.Data)
                    {
                        if (z.Id == null) continue;
                        string name = z.Metadata?.Name ?? "Unknown Zone";
                        string glId = z.Services?.FirstOrDefault(s => s.ResourceType == "grouped_light")?.ResourceId;
                        if (!string.IsNullOrEmpty(glId))
                        {
                            groupDict[z.Id] = name;
                            _roomGroupMap[name] = glId;
                        }
                    }
                }

                // 2. Fetch and group scenes per room
                var tempRoomScenes = new Dictionary<string, List<KeyValuePair<string, string>>>(StringComparer.OrdinalIgnoreCase);

                var scenes = await _client.GetScenesAsync();
                if (scenes != null && scenes.Data != null)
                {
                    foreach (var s in scenes.Data)
                    {
                        string sceneId = s.Id ?? "";
                        string sceneName = s.Metadata?.Name ?? "Unknown Scene";
                        if (s.Group != null && groupDict.ContainsKey(s.Group.ResourceId))
                        {
                            string roomName = groupDict[s.Group.ResourceId];
                            if (!tempRoomScenes.ContainsKey(roomName))
                                tempRoomScenes[roomName] = new List<KeyValuePair<string, string>>();

                            tempRoomScenes[roomName].Add(new KeyValuePair<string, string>(sceneName, sceneId));
                        }
                    }
                }

                var smartScenes = await _client.GetSmartScenesAsync();
                if (smartScenes != null && smartScenes.Data != null)
                {
                    foreach (var ss in smartScenes.Data)
                    {
                        string sceneId = ss.Id ?? "";
                        string sceneName = ss.Metadata?.Name ?? "Unknown Smart Scene";
                        if (ss.Group != null && groupDict.ContainsKey(ss.Group.ResourceId))
                        {
                            string roomName = groupDict[ss.Group.ResourceId];
                            if (!tempRoomScenes.ContainsKey(roomName))
                                tempRoomScenes[roomName] = new List<KeyValuePair<string, string>>();

                            tempRoomScenes[roomName].Add(new KeyValuePair<string, string>(sceneName, sceneId));
                        }
                    }
                }

                // 3. Sort scenes alphabetically per room & push clean names to SIMPL+
                _roomScenesMap.Clear();
                foreach (var kvp in tempRoomScenes)
                {
                    var sorted = kvp.Value.OrderBy(x => x.Key).ToList();
                    _roomScenesMap[kvp.Key] = sorted;
                    PushScenesToRoom(kvp.Key);
                }

                // 4. Fetch initial power state for registered room modules
                var groupedLights = await _client.GetGroupedLightsAsync();
                if (groupedLights != null && groupedLights.Data != null)
                {
                    foreach (var g in groupedLights.Data)
                    {
                        string glId = g.Id;
                        bool isOn = g.OnState != null && g.OnState.IsOn;

                        foreach (var roomKvp in _roomGroupMap)
                        {
                            if (roomKvp.Value.Equals(glId, StringComparison.OrdinalIgnoreCase))
                            {
                                if (_registeredRooms.ContainsKey(roomKvp.Key))
                                {
                                    _registeredRooms[roomKvp.Key].UpdatePowerFeedback(isOn);
                                }
                            }
                        }
                    }
                }

                // 5. Fetch initial power state for standalone light modules (Moved inside Task.Run)
                var lights = await _client.GetLightsAsync();
                if (lights != null && lights.Data != null)
                {
                    foreach (var l in lights.Data)
                    {
                        if (l.Id == null) continue;
                        string name = l.Metadata?.Name ?? "Unknown Light";
                        _lightIdMap[name] = l.Id;

                        bool isOn = l.OnState != null && l.OnState.IsOn;
                        if (_registeredLights.ContainsKey(name))
                        {
                            _registeredLights[name].UpdatePowerFeedback(isOn);
                        }
                    }
                }
            });
        }

        private void PushScenesToRoom(string roomName)
        {
            if (!_registeredRooms.ContainsKey(roomName) || !_roomScenesMap.ContainsKey(roomName)) return;

            var roomModule = _registeredRooms[roomName];
            var scenes = _roomScenesMap[roomName];

            for (ushort i = 0; i < 20; i++)
            {
                if (i < scenes.Count)
                    roomModule.UpdateSceneName((ushort)(i + 1), scenes[i].Key);
                else
                    roomModule.UpdateSceneName((ushort)(i + 1), "");
            }
        }

        private void HandleGroupLiveUpdate(HueLight updatedGroup)
        {
            if (updatedGroup?.Id == null || updatedGroup.OnState == null) return;
            bool isOn = updatedGroup.OnState.IsOn;

            foreach (var roomKvp in _roomGroupMap)
            {
                if (roomKvp.Value.Equals(updatedGroup.Id, StringComparison.OrdinalIgnoreCase))
                {
                    if (_registeredRooms.ContainsKey(roomKvp.Key))
                    {
                        _registeredRooms[roomKvp.Key].UpdatePowerFeedback(isOn);
                    }
                }
            }
        }

        private void HandleLightLiveUpdate(HueLight updatedLight)
        {
            if (updatedLight?.Id == null || updatedLight.OnState == null) return;
            bool isOn = updatedLight.OnState.IsOn;

            foreach (var lightKvp in _lightIdMap)
            {
                if (lightKvp.Value.Equals(updatedLight.Id, StringComparison.OrdinalIgnoreCase))
                {
                    if (_registeredLights.ContainsKey(lightKvp.Key))
                    {
                        _registeredLights[lightKvp.Key].UpdatePowerFeedback(isOn);
                    }
                }
            }
        }

        public void SetRoomPower(string roomName, bool state)
        {
            Task.Run(async () =>
            {
                if (_client == null) return;
                if (_roomGroupMap.ContainsKey(roomName))
                {
                    await _client.SetGroupPowerAsync(_roomGroupMap[roomName], state);
                }
            });
        }

        public void SetLightPower(string lightName, bool state)
        {
            Task.Run(async () =>
            {
                if (_client == null) return;
                if (_lightIdMap.ContainsKey(lightName))
                {
                    await _client.SetLightPowerAsync(_lightIdMap[lightName], state);
                }
            });
        }

        public void RecallRoomSceneByIndex(string roomName, ushort index)
        {
            Task.Run(async () =>
            {
                if (_client == null) return;
                if (_roomScenesMap.ContainsKey(roomName))
                {
                    var scenes = _roomScenesMap[roomName];
                    int targetIndex = index - 1;
                    if (targetIndex >= 0 && targetIndex < scenes.Count)
                    {
                        string sceneId = scenes[targetIndex].Value;
                        bool success = await _client.RecallSceneAsync(sceneId);
                        if (!success)
                        {
                            await _client.RecallSmartSceneAsync(sceneId);
                        }
                    }
                }
            });
        }

        public void RecallRoomSceneByName(string roomName, string sceneName)
        {
            Task.Run(async () =>
            {
                if (_client == null || string.IsNullOrEmpty(roomName) || string.IsNullOrEmpty(sceneName)) return;

                string cleanRoom = roomName.Trim();
                string searchName = sceneName.Trim();

                if (searchName.Equals("Off", StringComparison.OrdinalIgnoreCase))
                {
                    if (_roomGroupMap.ContainsKey(cleanRoom))
                        await _client.SetGroupPowerAsync(_roomGroupMap[cleanRoom], false);
                    return;
                }
                if (searchName.Equals("On", StringComparison.OrdinalIgnoreCase))
                {
                    if (_roomGroupMap.ContainsKey(cleanRoom))
                        await _client.SetGroupPowerAsync(_roomGroupMap[cleanRoom], true);
                    return;
                }

                if (_roomScenesMap.ContainsKey(cleanRoom))
                {
                    var scene = _roomScenesMap[cleanRoom].FirstOrDefault(s => s.Key.Equals(searchName, StringComparison.OrdinalIgnoreCase));
                    if (scene.Value != null)
                    {
                        bool success = await _client.RecallSceneAsync(scene.Value);
                        if (!success)
                        {
                            await _client.RecallSmartSceneAsync(scene.Value);
                        }
                    }
                }
            });
        }
    }

    // Child Room Class called directly from SIMPL+ Room symbols
    public class HueRoomModuleWrapper
    {
        private string _roomName;
        public RoomSceneUpdateDelegate UpdateSceneData { get; set; }
        public RoomPowerUpdateDelegate UpdatePowerData { get; set; }

        public HueRoomModuleWrapper() { }

        public void InitializeRoom(string roomName)
        {
            _roomName = roomName.Trim();
            if (HueBridgeWrapper.Instance != null)
            {
                HueBridgeWrapper.Instance.RegisterRoom(_roomName, this);
            }
        }

        public void SetRoomPower(ushort state)
        {
            if (HueBridgeWrapper.Instance != null && !string.IsNullOrEmpty(_roomName))
            {
                HueBridgeWrapper.Instance.SetRoomPower(_roomName, state > 0);
            }
        }

        public void RecallScene(ushort index)
        {
            if (HueBridgeWrapper.Instance != null && !string.IsNullOrEmpty(_roomName))
            {
                HueBridgeWrapper.Instance.RecallRoomSceneByIndex(_roomName, index);
            }
        }

        public void RecallSceneByName(SimplSharpString sceneName)
        {
            if (HueBridgeWrapper.Instance != null && !string.IsNullOrEmpty(_roomName) && sceneName != null)
            {
                HueBridgeWrapper.Instance.RecallRoomSceneByName(_roomName, sceneName.ToString());
            }
        }

        internal void UpdateSceneName(ushort index, string name)
        {
            if (UpdateSceneData != null)
                UpdateSceneData(index, (SimplSharpString)name);
        }

        internal void UpdatePowerFeedback(bool isOn)
        {
            if (UpdatePowerData != null)
                UpdatePowerData((ushort)(isOn ? 1 : 0));
        }
    }

    // Child Light Class called directly from SIMPL+ Light symbols
    public class HueLightModuleWrapper
    {
        private string _lightName;
        public LightPowerUpdateDelegate UpdatePowerData { get; set; }
        private bool _currentState = false;

        public HueLightModuleWrapper() { }

        public void InitializeLight(string lightName)
        {
            _lightName = lightName.Trim();
            if (HueBridgeWrapper.Instance != null)
            {
                HueBridgeWrapper.Instance.RegisterLight(_lightName, this);
            }
        }

        public void SetLightPower(ushort state)
        {
            if (HueBridgeWrapper.Instance != null && !string.IsNullOrEmpty(_lightName))
            {
                HueBridgeWrapper.Instance.SetLightPower(_lightName, state > 0);
            }
        }

        public void ToggleLight()
        {
            if (HueBridgeWrapper.Instance != null && !string.IsNullOrEmpty(_lightName))
            {
                HueBridgeWrapper.Instance.SetLightPower(_lightName, !_currentState);
            }
        }

        internal void UpdatePowerFeedback(bool isOn)
        {
            _currentState = isOn;
            if (UpdatePowerData != null)
                UpdatePowerData((ushort)(isOn ? 1 : 0));
        }
    }
}