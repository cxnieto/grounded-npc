using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace GroundedNpc
{
    public readonly struct Line
    {
        public readonly string Role, Text;
        public Line(string role, string text) { Role = role; Text = text; }
    }

    public sealed class Prompt
    {
        public List<Line> Lines = new List<Line>();
        /// JSON schema the reply has to follow, or null to only ask for JSON.
        public Dictionary<string, object> Schema;
        public int MaxTokens = 120;
    }

    public sealed class Reply
    {
        public string Text = "";
        public double FirstTokenMs, TotalMs;
        /// Zero when the server doesn't report them.
        public int PromptTokens, CachedTokens, OutputTokens;
    }

    public interface ILanguageModel
    {
        string Name { get; }
        Task<Reply> Ask(Prompt prompt, CancellationToken cancel);
    }
}
