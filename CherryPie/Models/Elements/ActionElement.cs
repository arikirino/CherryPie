using FFXIVClientStructs.FFXIV.Client.Game;
using Dalamud.Bindings.ImGui;
using Lumina.Excel;
using Lumina.Excel.Sheets;
using Newtonsoft.Json;
using System;
using System.Numerics;
using System.Reflection;
using CherryPie.Helpers;
using LuminaAction = Lumina.Excel.Sheets.Action;

namespace CherryPie.Models.Elements
{
    public class ActionElement : RingElement
    {
        private uint _actionId;

        [JsonProperty]
        public uint ActionID
        {
            get => _actionId;
            set
            {
                _actionId = value;

                if (value > 0)
                {
                    ExcelSheet<LuminaAction>? sheet = Plugin.DataManager.GetExcelSheet<LuminaAction>();
                    Data = sheet?.GetRow(value);

                    IconID = Data?.Icon ?? 0;
                }
                else
                {
                    Data = null;
                    IconID = 0;
                }
            }
        }

        [JsonIgnore] public LuminaAction? Data { get; private set; }

        public ActionElement(uint actionId)
        {
            ActionID = actionId;
        }

        public ActionElement() : this(0) { }

        public override unsafe void ExecuteAction()
        {
            if (_actionId == 0) return;

            ActionManager* am = ActionManager.Instance();
            if (am != null)
            {
                uint adjustedId = am->GetAdjustedActionId(_actionId);
                am->UseAction(ActionType.Action, adjustedId);
            }
        }

        public override bool IsValid()
        {
            if (_actionId == 0 || !Data.HasValue) return false;

            uint jobId = Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId ?? 0;
            if (jobId == 0) return false;

            return JobsHelper.Instance.ClassJobCategoryContainsJob(Data.Value.ClassJobCategory.RowId, jobId);
        }

        public override string InvalidReason()
        {
            return "This action won't show on the current Job.";
        }

        public override string Description()
        {
            return Data.HasValue ? Data.Value.Name.ToString() : "";
        }

        public override void Draw(Vector2 position, Vector2 size, float scale, bool selected, uint color, float alpha, bool tooltip, ImDrawListPtr drawList)
        {
            base.Draw(position, size, scale, selected, color, alpha, tooltip, drawList);

            size = size * scale;

            if (Plugin.Settings.ShowCooldowns)
            {
                CooldownInfo info = CooldownHelper.GetCooldownInfo(ActionType.Action, ActionID);
                DrawHelper.DrawCooldown(ActionType.Action, in info, position, size, scale, drawList, alpha);

                if (info.MaxCharges > 1 && alpha > 0.01f)
                {
                    string text = DrawHelper.GetCachedIntString(info.Charges);
                    Vector2 textPos = position + (size / 2f) - new Vector2(4 * scale, 6 * scale);

                    uint aByte = (uint)(Math.Clamp(alpha, 0f, 1f) * 255f + 0.5f) << 24;
                    uint redColor = aByte | 0x000149C6u;
                    uint whiteColor = aByte | 0x00FFFFFFu;
                    uint fillColor = info.Charges == 0 ? redColor : whiteColor;
                    uint outlineColor = info.Charges == 0 ? whiteColor : redColor;
                    DrawHelper.DrawOutlinedText(text, textPos, true, scale, fillColor, outlineColor, drawList);
                }
            }
        }
    }
}
