using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace GroundedNpc
{
    /// Finds a model on this computer and gives it to every character: first one shipped with the game, then Ollama, then a llama-server that is already open.
    /// Without any of them the characters answer to keywords. -npc-url and -npc-model on the command line win over all.
    public class LocalModel : MonoBehaviour
    {
        [SerializeField, Tooltip("Model to ask Ollama for. If it isn't there, the first one that is")] string ollamaModel = "qwen2.5";
        [SerializeField, Tooltip("Folder in StreamingAssets with llama-server.exe and one .gguf file")] string bundled = "llm";
        [SerializeField] int port = 8093, context = 8192, gpuLayers = 99;
        [SerializeField] float timeout = 30f;
        [SerializeField] Grip grip = Grip.Ids;

        Process server;
        public ILanguageModel Model { get; private set; } = new KeywordModel();
        public string Status { get; private set; } = "Looking for a model";
        public bool Ready { get; private set; }

        async void Start()
        {
            try { Model = await Find() ?? Model; }
            catch (Exception e) { UnityEngine.Debug.LogException(e); }
            if (!this) { (Model as IDisposable)?.Dispose(); return; }
            Status = Model is KeywordModel ? "No local model: answers by keywords" : Model.Name;
            foreach (var n in FindObjectsByType<Npc>(FindObjectsSortMode.None)) (n.Mind.Model, n.Mind.Grip) = (Model, grip);
            // The first question would have to wait for the model to load, and a big one can take more than a minute.
            if (Model is ChatClient) Status = "Loading " + Model.Name;
            if (Model is ChatClient chat) try { using var loading = new ChatClient(chat.Url, chat.Name, 240); await loading.Ask(new Prompt { Lines = { new Line("user", "Say hi as JSON with a say field.") }, MaxTokens = 16 }, default); } catch (Exception e) { UnityEngine.Debug.LogWarning(e.Message); }
            if (Model is ChatClient) Status = Model.Name;
            Ready = true;
        }

        async Task<ILanguageModel> Find()
        {
            string url = Argument("-npc-url"), name = Argument("-npc-model");
            if (url != null) return await Pick(url, name ?? ollamaModel);
            if (Bundled(out var exe, out var gguf))
            {
                Launch(exe, gguf);
                string own = $"http://127.0.0.1:{port}/v1";
                for (int i = 0; i < 120 && this && !server.HasExited; i++)
                {
                    if (await Pick(own, Path.GetFileName(gguf)) is { } m) return m;
                    await Task.Delay(500);
                }
            }
            return await Pick(ChatClient.Ollama, name ?? ollamaModel) ?? await Pick(ChatClient.LlamaServer, name ?? "");
        }

        async Task<ILanguageModel> Pick(string url, string wanted)
        {
            var all = await ChatClient.Models(url);
            if (all == null || all.Count == 0) return null;
            string name = all.FirstOrDefault(m => m == wanted) ?? all.FirstOrDefault(m => wanted.Length > 0 && m.StartsWith(wanted, StringComparison.OrdinalIgnoreCase)) ?? all[0];
            return name == null ? null : new ChatClient(url, name, timeout);
        }

        bool Bundled(out string exe, out string gguf)
        {
            string folder = Path.Combine(Application.streamingAssetsPath, bundled);
            exe = Path.Combine(folder, "llama-server.exe");
            gguf = Directory.Exists(folder) ? Directory.GetFiles(folder, "*.gguf").FirstOrDefault() : null;
            return gguf != null && File.Exists(exe);
        }

        void Launch(string exe, string gguf)
        {
            Status = "Starting " + Path.GetFileName(gguf);
            server = Process.Start(new ProcessStartInfo(exe, $"-m \"{gguf}\" --host 127.0.0.1 --port {port} -c {context} -ngl {gpuLayers} -np 1")
            { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(exe) });
        }

        static string Argument(string name)
        {
            var all = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(all, name);
            return i >= 0 && i + 1 < all.Length ? all[i + 1] : null;
        }

        void OnDestroy()
        {
            (Model as IDisposable)?.Dispose();
            if (server == null) return;
            if (!server.HasExited) server.Kill();
            server.Dispose();
        }
    }
}
