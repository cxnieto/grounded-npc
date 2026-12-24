using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace GroundedNpc
{
    /// Ollama and llama-server both speak the OpenAI chat format, so one client covers the two.
    public sealed class ChatClient : ILanguageModel, IDisposable
    {
        /// The number and not "localhost": on Windows that tries IPv6 first and loses two seconds.
        public const string Ollama = "http://127.0.0.1:11434/v1", LlamaServer = "http://127.0.0.1:8080/v1";

        readonly HttpClient http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        readonly string url, model;
        readonly double timeout;
        public double Temperature { get; set; } = 0.4;
        public int Seed { get; set; } = 7;
        public string Name => model;
        public string Url => url;

        public ChatClient(string url, string model, double timeoutSeconds = 60)
        {
            (this.url, this.model, timeout) = (url.TrimEnd('/'), model, timeoutSeconds);
        }

        /// The chat models the server runs on this computer, or null when there is no server. Ollama also lists models of its cloud, and those are left out.
        public static async Task<List<string>> Models(string url, double timeoutSeconds = 5)
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(timeoutSeconds) };
            try
            {
                var all = Json.Object(await http.GetStringAsync(url.TrimEnd('/') + "/models").ConfigureAwait(false));
                return all != null && all.TryGetValue("data", out var d) && d is List<object> list
                    ? list.OfType<Dictionary<string, object>>().Select(m => m.TryGetValue("id", out var id) ? id as string : null).Where(id => id != null && !id.EndsWith("cloud") && !id.Contains("embed")).ToList()
                    : new List<string>();
            }
            catch (Exception e) when (e is HttpRequestException || e is OperationCanceledException) { return null; }
        }

        public async Task<Reply> Ask(Prompt prompt, CancellationToken cancel)
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
            limit.CancelAfter(TimeSpan.FromSeconds(timeout));
            string body = Body(prompt);
            var clock = Stopwatch.StartNew();
            // The server may have closed an idle connection, and the next request finds out by failing.
            try { return await Send(body, clock, limit.Token).ConfigureAwait(false); }
            catch (HttpRequestException) when (!limit.IsCancellationRequested) { return await Send(body, clock, limit.Token).ConfigureAwait(false); }
        }

        string Body(Prompt p) => Json.Write(new Dictionary<string, object>
        {
            ["model"] = model,
            ["temperature"] = Temperature,
            ["seed"] = Seed,
            ["max_tokens"] = p.MaxTokens,
            // Thinking would come before the first word, and nobody reads it.
            ["reasoning_effort"] = "none",
            ["stream"] = true,
            ["stream_options"] = new Dictionary<string, object> { ["include_usage"] = true },
            ["messages"] = p.Lines.Select(l => new Dictionary<string, object> { ["role"] = l.Role, ["content"] = l.Text }),
            ["response_format"] = p.Schema == null
                ? new Dictionary<string, object> { ["type"] = "json_object" }
                : new Dictionary<string, object> { ["type"] = "json_schema", ["json_schema"] = new Dictionary<string, object> { ["name"] = "turn", ["strict"] = true, ["schema"] = p.Schema } }
        });

        async Task<Reply> Send(string body, Stopwatch clock, CancellationToken cancel)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, url + "/chat/completions") { Content = new StringContent(body, Encoding.UTF8, "application/json") };
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancel).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException($"{url}: HTTP {(int)response.StatusCode} {await response.Content.ReadAsStringAsync().ConfigureAwait(false)}");
            using var stop = cancel.Register(response.Dispose);
            using var reader = new StreamReader(await response.Content.ReadAsStreamAsync().ConfigureAwait(false), Encoding.UTF8);
            var reply = new Reply();
            var text = new StringBuilder();
            try
            {
                while (await reader.ReadLineAsync().ConfigureAwait(false) is { } line)
                {
                    if (!line.StartsWith("data:", StringComparison.Ordinal) || !(Json.Object(line.Substring(5)) is { } part)) continue;
                    if (part.TryGetValue("choices", out var c) && c is List<object> { Count: > 0 } choices && choices[0] is Dictionary<string, object> choice
                        && choice.TryGetValue("delta", out var d) && d is Dictionary<string, object> delta && delta.TryGetValue("content", out var piece) && piece is string { Length: > 0 } s)
                    {
                        if (text.Length == 0) reply.FirstTokenMs = clock.Elapsed.TotalMilliseconds;
                        text.Append(s);
                    }
                    if (part.TryGetValue("usage", out var u) && u is Dictionary<string, object> usage) Usage(reply, usage);
                }
            }
            catch (Exception e) when (cancel.IsCancellationRequested && !(e is OperationCanceledException)) { throw new OperationCanceledException(cancel); }
            cancel.ThrowIfCancellationRequested();
            reply.Text = text.ToString();
            reply.TotalMs = clock.Elapsed.TotalMilliseconds;
            return reply;
        }

        static void Usage(Reply r, Dictionary<string, object> usage)
        {
            static int Number(Dictionary<string, object> m, string key) => m.TryGetValue(key, out var v) && v is double n ? (int)n : 0;
            r.PromptTokens = Number(usage, "prompt_tokens");
            r.OutputTokens = Number(usage, "completion_tokens");
            if (usage.TryGetValue("prompt_tokens_details", out var d) && d is Dictionary<string, object> details) r.CachedTokens = Number(details, "cached_tokens");
        }

        public void Dispose() => http.Dispose();
    }
}
