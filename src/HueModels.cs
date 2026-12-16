using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace PhilipsHueAPI_V2
{
    // The root payload containing the array of lights
    public class HueLightsResponse
    {
        [JsonProperty("errors")]
        public List<object> Errors { get; set; }

        [JsonProperty("data")]
        public List<HueLight> Data { get; set; }
    }

    // The individual light entity
    public class HueLight
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("metadata")]
        public HueMetadata Metadata { get; set; }

        [JsonProperty("on")]
        public HueOn OnState { get; set; }

        [JsonProperty("dimming")]
        public HueDimming Dimming { get; set; }

        [JsonProperty("type")]
        public string Type { get; set; }
    }

    // Nested objects to match the Hue JSON hierarchy
    public class HueMetadata
    {
        [JsonProperty("name")]
        public string Name { get; set; }
    }

    public class HueOn
    {
        [JsonProperty("on")]
        public bool IsOn { get; set; }
    }

    public class HueDimming
    {
        [JsonProperty("brightness")]
        public double Brightness { get; set; }
    }

    public class HueEventMessage
    {
        [JsonProperty("type")]
        public string Type { get; set; }

        [JsonProperty("data")]
        public List<HueLight> Data { get; set; }
    }
    // Generic responses for endpoints
    public class HueRoomResponse
    {
        [JsonProperty("data")]
        public List<HueRoom> Data { get; set; }
    }

    public class HueSceneResponse
    {
        [JsonProperty("data")]
        public List<HueScene> Data { get; set; }
    }

    // Room/Zone Entity
    public class HueRoom
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("metadata")]
        public HueMetadata Metadata { get; set; }

        [JsonProperty("services")]
        public List<HueResourceIdentifier> Services { get; set; }
    }

    // Identifies the grouped_light UUID linked to a room
    public class HueResourceIdentifier
    {
        [JsonProperty("rid")]
        public string ResourceId { get; set; }

        [JsonProperty("rtype")]
        public string ResourceType { get; set; }
    }

    // Scene Entity (works for both standard and smart scenes)
    public class HueScene
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("metadata")]
        public HueMetadata Metadata { get; set; }

        [JsonProperty("group")]
        public HueResourceIdentifier Group { get; set; }
    }

    public class HueGroupedLightResponse
    {
        [JsonProperty("data")]
        public List<HueLight> Data { get; set; }
    }
}