using Dalamud.Bindings.ImGui;
using System.Numerics;
using CherryPie.Helpers;

namespace CherryPie.Models.Elements
{
    public class CommandElement : RingElement
    {
        public string Name;
        public string Command;
        public bool DrawText;
        public bool DrawTextOnlyWhenSelected;

        public CommandElement(string name, string command, bool drawText, bool drawTextOnlyWhenSelected, uint iconId)
        {
            Name = name;
            Command = command;
            DrawText = drawText;
            DrawTextOnlyWhenSelected = drawTextOnlyWhenSelected;
            IconID = iconId;
        }

        public CommandElement() : this("New Command", "", true, false, 66001) { }

        public override string Description()
        {
            string flatName = Name.Replace("\r", "").Replace("\n", " ");
            string flatCmd = Command.Replace("\r", "").Replace("\n", " ; ");
            return $"{flatName} ({flatCmd})";
        }

        public override void ExecuteAction()
        {
            if (string.IsNullOrWhiteSpace(Command)) return;

            if (Command.IndexOf('\n') < 0)
            {
                Chat.ExecuteCommand(Command.Trim());
                return;
            }

            string[] lines = Command.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.StartsWith('/'))
                {
                    Chat.ExecuteCommand(line);
                }
            }
        }

        public override string InvalidReason()
        {
            return "Start with a / command.";
        }

        public override bool IsValid()
        {
            if (string.IsNullOrWhiteSpace(Command)) return false;
            return Command.TrimStart().StartsWith('/');
        }

        public override void Draw(Vector2 position, Vector2 size, float scale, bool selected, uint color, float alpha, bool tooltip, ImDrawListPtr drawList)
        {
            base.Draw(position, size, scale, selected, color, alpha, tooltip, drawList);

            // name
            if (!DrawText) { return; }

            if (!DrawTextOnlyWhenSelected || (DrawTextOnlyWhenSelected && selected))
            {
                DrawHelper.DrawOutlinedText(Name, position, true, scale, drawList, null, alpha);
            }
        }
    }
}
