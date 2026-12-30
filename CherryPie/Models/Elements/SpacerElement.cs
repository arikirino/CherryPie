using Dalamud.Bindings.ImGui;
using System.Numerics;

namespace CherryPie.Models.Elements
{
    public class SpacerElement : RingElement
    {
        public SpacerElement()
        {
            IconID = 0;
        }

        public override void ExecuteAction() { }

        public override bool IsValid() => true;

        public override string InvalidReason() => "";

        public override string Description() => "Empty slot";

        public override void Draw(Vector2 position, Vector2 size, float scale, bool selected, uint color, float alpha, bool tooltip, ImDrawListPtr drawList)
        {
            // Invisible during normal use; subtle dashed/outlined placeholder is drawn in Ring.DrawGrid only while previewing.
        }

        public void DrawPreviewPlaceholder(Vector2 position, Vector2 size, float scale, bool selected, uint color, float alpha, ImDrawListPtr drawList)
        {
            Vector2 scaled = size * scale;
            Vector2 min = position - scaled * 0.5f;
            Vector2 max = min + scaled;
            float radius = System.MathF.Min(scaled.X, scaled.Y) * 0.14f;

            uint fill = selected && (color & 0xFF000000u) != 0
                ? (color & 0x00FFFFFFu) | 0x33000000u
                : ImGui.ColorConvertFloat4ToU32(new Vector4(1f, 1f, 1f, 0.06f * alpha));
            uint border = ImGui.ColorConvertFloat4ToU32(new Vector4(1f, 1f, 1f, (selected ? 0.55f : 0.25f) * alpha));

            drawList.AddRectFilled(min, max, fill, radius);
            drawList.AddRect(min, max, border, radius, ImDrawFlags.None, 1.25f * scale);
        }
    }
}
