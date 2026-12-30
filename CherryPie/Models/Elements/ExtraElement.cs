using Dalamud.Bindings.ImGui;
using FFXIVClientStructs.FFXIV.Client.Game;
using System.Numerics;
using CherryPie.Helpers;

namespace CherryPie.Models.Elements
{
    public enum ExtraActionKind
    {
        Mount = 0,
        Minion = 1,
        Fashion = 2,
        Waymark = 3,
    }

    public class ExtraElement : RingElement
    {
        public ExtraActionKind Kind;
        public uint TargetID;
        public string Name;
        public bool DrawText;
        public bool DrawTextOnlyWhenSelected;

        public ExtraElement(ExtraActionKind kind, uint targetId, string name, bool drawText, bool drawTextOnlyWhenSelected, uint iconId)
        {
            Kind = kind;
            TargetID = targetId;
            Name = name;
            DrawText = drawText;
            DrawTextOnlyWhenSelected = drawTextOnlyWhenSelected;
            IconID = iconId;
        }

        public ExtraElement() : this(ExtraActionKind.Mount, 0, "", false, false, 0) { }

        public override string UserFriendlyName() => Kind switch
        {
            ExtraActionKind.Mount => "Mount",
            ExtraActionKind.Minion => "Minion",
            ExtraActionKind.Fashion => "Fashion",
            ExtraActionKind.Waymark => "Waymark",
            _ => "Extra",
        };

        public override unsafe void ExecuteAction()
        {
            if (TargetID == 0 && Kind != ExtraActionKind.Waymark) return;

            ActionManager* am = ActionManager.Instance();
            if (am == null) return;

            ActionType actionType = Kind switch
            {
                ExtraActionKind.Mount => ActionType.Mount,
                ExtraActionKind.Minion => ActionType.Companion,
                ExtraActionKind.Fashion => ActionType.Ornament,
                ExtraActionKind.Waymark => ActionType.FieldMarker,
                _ => ActionType.None,
            };

            if (actionType != ActionType.None)
            {
                am->UseAction(actionType, TargetID);
            }
        }

        public override bool IsValid() => !string.IsNullOrEmpty(Name) && (TargetID > 0 || Kind == ExtraActionKind.Waymark);

        public override string InvalidReason() => "Pick a mount, minion, fashion accessory, or waymark.";

        public override string Description() => Name;

        public override void Draw(Vector2 position, Vector2 size, float scale, bool selected, uint color, float alpha, bool tooltip, ImDrawListPtr drawList)
        {
            base.Draw(position, size, scale, selected, color, alpha, tooltip, drawList);

            if (DrawText && (!DrawTextOnlyWhenSelected || selected) && !string.IsNullOrEmpty(Name))
            {
                DrawHelper.DrawOutlinedText(Name, position, false, scale, drawList, null, alpha);
            }
        }
    }
}
