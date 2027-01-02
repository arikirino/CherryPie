using Dalamud.Logging;
using Dalamud.Bindings.ImGui;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.RegularExpressions;
using CherryPie.Helpers;

namespace CherryPie.Models.Elements
{
    public enum IconSource
    {
        Game = 0,
        Dalamud = 1,
        Custom = 2,
        Plugin = 3
    }

    [JsonConverter(typeof(RingElementConverter))]
    public abstract class RingElement
    {
        public uint IconID { get; set; }
        public IconSource IconType { get; set; } = IconSource.Game;
        public int FontAwesomeIconId { get; set; } = 0;
        public Vector4 IconColor { get; set; } = Vector4.One;
        public string CustomIconPath { get; set; } = "";
        public ItemBorder Border { get; set; } = ItemBorder.GlobalBorderSettingsCopy();

        public virtual void Draw(Vector2 position, Vector2 size, float scale, bool selected, uint color, float alpha, bool tooltip, ImDrawListPtr drawList)
        {
            size = size * scale;

            if (selected && (color & 0xFF000000u) != 0)
            {
                float offset = (Border.Thickness + 4) * scale;
                Vector2 borderSize = new Vector2(size.X + offset, size.Y + offset);
                Vector2 borderPos = position - borderSize / 2;
                float highlightRadius = MathF.Max(Border.Radius * scale + offset * 0.5f, MathF.Min(size.X, size.Y) * 0.16f);
                drawList.AddRectFilled(borderPos, borderPos + borderSize, color, highlightRadius);
            }

            position = position - size / 2f;
            if (MathF.Abs(size.X - MathF.Round(size.X)) < 0.05f && MathF.Abs(size.Y - MathF.Round(size.Y)) < 0.05f)
            {
                position = new Vector2(MathF.Round(position.X), MathF.Round(position.Y));
                size = new Vector2(MathF.Round(size.X), MathF.Round(size.Y));
            }
            DrawHelper.DrawElementIcon(this, position, size, alpha, drawList);

            if (Border.Thickness > 0)
            {
                uint c = ImGui.ColorConvertFloat4ToU32(new Vector4(Border.Color.X, Border.Color.Y, Border.Color.Z, alpha));
                drawList.AddRect(position, position + size, c, Border.Radius * scale, ImDrawFlags.None, Border.Thickness * scale);
            }

            if (tooltip && ImGui.IsMouseHoveringRect(position, position + size))
            {
                ImGui.SetTooltip(UserFriendlyName() + ": " + Description());
            }
        }

        public abstract void ExecuteAction();

        public abstract bool IsValid();

        public abstract string InvalidReason();

        public abstract string Description();

        private static readonly Regex _camelCaseRegex = new(
            @"(?<=[A-Z])(?=[A-Z][a-z]) | (?<=[^A-Z])(?=[A-Z]) | (?<=[A-Za-z])(?=[^A-Za-z])",
            RegexOptions.IgnorePatternWhitespace | RegexOptions.Compiled);

        private static readonly Dictionary<Type, string> _friendlyNameCache = new();

        public virtual string UserFriendlyName()
        {
            Type type = GetType();
            if (_friendlyNameCache.TryGetValue(type, out string? cached))
            {
                return cached;
            }

            string str = type.Name.Replace("Element", "");
            string result = _camelCaseRegex.Replace(str, " ");
            _friendlyNameCache[type] = result;
            return result;
        }

        public virtual bool isHQ() => false;

        public RingElement? Clone()
        {
            var settings = new JsonSerializerSettings
            {
                TypeNameAssemblyFormatHandling = TypeNameAssemblyFormatHandling.Simple,
                TypeNameHandling = TypeNameHandling.Objects
            };
            string json = JsonConvert.SerializeObject(this, settings);
            return JsonConvert.DeserializeObject<RingElement>(json);
        }
    }

    internal class RingElementConverter : JsonConverter
    {
        public override bool CanConvert(Type objectType)
        {
            return (objectType == typeof(RingElement));
        }

        private static void ApplyIconFields(RingElement element, JObject jo)
        {
            if (jo.GetValue("IconType") != null)
            {
                element.IconType = (IconSource)(jo.Value<int?>("IconType") ?? 0);
            }
            if (jo.GetValue("FontAwesomeIconId") != null)
            {
                element.FontAwesomeIconId = jo.Value<int?>("FontAwesomeIconId") ?? 0;
            }
            if (jo.GetValue("IconColor") != null)
            {
                element.IconColor = jo.GetValue("IconColor")?.ToObject<Vector4>() ?? Vector4.One;
            }
            if (jo.GetValue("CustomIconPath") != null)
            {
                element.CustomIconPath = jo.Value<string>("CustomIconPath") ?? "";
            }
        }

        public override object ReadJson(JsonReader reader, Type objectType, object? existingValue, JsonSerializer serializer)
        {
            try
            {
                JObject jo = JObject.Load(reader);

                string? type = jo.Value<string>("$type");
                if (type != null)
                {
                    ItemBorder border = jo.GetValue("Border")?.ToObject<ItemBorder>() ?? ItemBorder.Default();
                    RingElement? result = null;

                    if (type.Contains("ActionElement"))
                    {
                        uint actionId = jo.Value<uint>("ActionID");
                        result = new ActionElement(actionId);
                    }
                    else if (type.Contains("ItemElement"))
                    {
                        uint itemId = jo.Value<uint>("ItemID");
                        bool hq = jo.Value<bool>("HQ");
                        string name = jo.Value<string>("Name") ?? "";
                        uint iconId = jo.Value<uint>("IconID");
                        result = new ItemElement(itemId, hq, name, iconId);
                    }
                    else if (type.Contains("GearSetElement"))
                    {
                        uint gearSetId = jo.Value<uint>("GearSetID");
                        bool useId = jo.GetValue("UseID") != null ? jo.Value<bool>("UseID") : true;
                        string name = jo.Value<string>("GearSetName") ?? "";
                        bool drawText = jo.GetValue("DrawText") != null ? jo.Value<bool>("DrawText") : true;
                        bool drawTextOnlyWhenSelected = jo.GetValue("DrawTextOnlyWhenSelected") != null ? jo.Value<bool>("DrawTextOnlyWhenSelected") : false;
                        uint jobId = jo.Value<uint>("JobID");
                        result = new GearSetElement(gearSetId, useId, name, drawText, drawTextOnlyWhenSelected, jobId);
                    }
                    else if (type.Contains("GameMacro"))
                    {
                        string name = jo.Value<string>("Name") ?? "";
                        int id = jo.Value<int>("Identifier");
                        bool shared = jo.GetValue("IsShared") != null ? jo.Value<bool>("IsShared") : false;
                        bool drawText = jo.GetValue("DrawText") != null ? jo.Value<bool>("DrawText") : true;
                        bool drawTextOnlyWhenSelected = jo.GetValue("DrawTextOnlyWhenSelected") != null ? jo.Value<bool>("DrawTextOnlyWhenSelected") : false;
                        uint iconId = jo.Value<uint>("IconID");
                        result = new GameMacroElement(name, id, shared, drawText, drawTextOnlyWhenSelected, iconId);
                    }
                    else if (type.Contains("Macro") || type.Contains("Command"))
                    {
                        string name = jo.Value<string>("Name") ?? "";
                        string command = jo.Value<string>("Command") ?? "";
                        bool drawText = jo.GetValue("DrawText") != null ? jo.Value<bool>("DrawText") : true;
                        bool drawTextOnlyWhenSelected = jo.GetValue("DrawTextOnlyWhenSelected") != null ? jo.Value<bool>("DrawTextOnlyWhenSelected") : false;
                        uint iconId = jo.Value<uint>("IconID");
                        result = new CommandElement(name, command, drawText, drawTextOnlyWhenSelected, iconId);
                    }
                    else if (type.Contains("EmoteElement"))
                    {
                        string name = jo.Value<string>("Name") ?? "";
                        string command = jo.Value<string>("Command") ?? "";
                        bool drawText = jo.GetValue("DrawText") != null ? jo.Value<bool>("DrawText") : true;
                        bool drawTextOnlyWhenSelected = jo.GetValue("DrawTextOnlyWhenSelected") != null ? jo.Value<bool>("DrawTextOnlyWhenSelected") : false;
                        uint iconId = jo.Value<uint>("IconID");
                        result = new EmoteElement(name, command, drawText, drawTextOnlyWhenSelected, iconId);
                    }
                    else if (type.Contains("SpacerElement"))
                    {
                        result = new SpacerElement();
                    }
                    else if (type.Contains("ExtraElement"))
                    {
                        ExtraActionKind kind = (ExtraActionKind)(jo.Value<int?>("Kind") ?? 0);
                        uint targetId = jo.Value<uint>("TargetID");
                        string name = jo.Value<string>("Name") ?? "";
                        bool drawText = jo.GetValue("DrawText") != null && jo.Value<bool>("DrawText");
                        bool drawTextOnlyWhenSelected = jo.GetValue("DrawTextOnlyWhenSelected") != null && jo.Value<bool>("DrawTextOnlyWhenSelected");
                        uint iconId = jo.Value<uint>("IconID");
                        result = new ExtraElement(kind, targetId, name, drawText, drawTextOnlyWhenSelected, iconId);
                    }
                    else if (type.Contains("NestedRing"))
                    {
                        string ringName = jo.Value<string>("RingName") ?? "";
                        float activationTime = jo.Value<float>("ActivationTime");
                        activationTime = activationTime == 0 ? 1 : activationTime;
                        bool drawText = jo.GetValue("DrawText") != null ? jo.Value<bool>("DrawText") : true;
                        bool drawTextOnlyWhenSelected = jo.GetValue("DrawTextOnlyWhenSelected") != null ? jo.Value<bool>("DrawTextOnlyWhenSelected") : false;
                        bool keepCenter = jo.GetValue("KeepCenter") != null ? jo.Value<bool>("KeepCenter") : true;
                        bool clickToActivate = jo.GetValue("ClickToActivate") != null ? jo.Value<bool>("ClickToActivate") : false;
                        uint iconId = jo.Value<uint>("IconID");

                        NestedRingElement element = new NestedRingElement(ringName, activationTime, drawText, keepCenter, clickToActivate, iconId);
                        element.DrawTextOnlyWhenSelected = drawTextOnlyWhenSelected;
                        result = element;
                    }

                    if (result != null)
                    {
                        result.Border = border;
                        ApplyIconFields(result, jo);
                        return result;
                    }
                }
            }
            catch (Exception e)
            {
                Plugin.Logger.Error(e.Message);
            }

            return new ActionElement(0);
        }

        public override bool CanWrite
        {
            get { return false; }
        }

        public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer)
        {

        }
    }
}
