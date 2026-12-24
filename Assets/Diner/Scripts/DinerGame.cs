using System.Collections.Generic;
using System.Linq;
using Diner.Core;
using GroundedNpc;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// The night: who you talk to, what is left to do and how it ends.
public class DinerGame : MonoBehaviour
{
    const float TalkRange = 2.4f, TalkTime = 1.6f, PerLetter = 0.055f;

    [SerializeField] Kit kit;
    [SerializeField] Janitor janitor;
    [SerializeField] CamRig rig;
    [SerializeField] AudioSource music;

    NpcWorld world;
    LocalModel model;
    Npc near, partner;
    bool asked, over;
    float leave;

    Ui ui;
    Text goals, prompt, thoughts, who, status;
    RectTransform talk, mind, ending, hint, list;
    InputField input;
    readonly List<PushButton> openers = new();
    readonly Dictionary<Npc, Bubble> bubbles = new();

    public void Set(Kit kit, Janitor janitor, CamRig rig, AudioSource music) => (this.kit, this.janitor, this.rig, this.music) = (kit, janitor, rig, music);

    void Start()
    {
        world = FindAnyObjectByType<NpcWorld>();
        model = FindAnyObjectByType<LocalModel>();
        world.Done += (_, _) => Changed();
        Build();
        foreach (var n in FindObjectsByType<Npc>(FindObjectsSortMode.None))
        {
            var npc = n;
            bubbles[n] = new Bubble(ui, n.transform);
            n.Said += line => bubbles[npc].Say(line, TalkTime + line.Length * PerLetter);
            n.Answered += t => { Think(npc, t); if (Story.Ends(world.World, npc.Id, t.Heard) && !t.Fallback) End(); };
        }
        Changed();
    }

    void Build()
    {
        ui = new Ui(kit);
        if (!EventSystem.current) new GameObject("Events", typeof(EventSystem), typeof(InputSystemUIInputModule));
        list = ui.Block(ui.Root, Ui.TopLeft, new Vector2(40f, 40f), new Vector2(560f, 210f), Ui.Paper, Ui.PaperShade);
        ui.Label(list, "Before we close", 38, Ui.TopLeft, new Vector2(26f, 14f), Ui.Ink);
        goals = ui.Lines(list, "", 28, Ui.TopLeft, new Vector2(26f, 72f), Ui.Night, new Vector2(510f, 130f));
        status = ui.Label(list, "", 22, Ui.TopLeft, new Vector2(4f, 232f), Ui.Paper, false);

        hint = ui.Box(ui.Root, "Hint", Ui.Bottom, new Vector2(0f, -60f), new Vector2(520f, 76f));
        ui.Fill(hint, Ui.Middle, Vector2.zero, new Vector2(520f, 76f), Ui.Ink);
        prompt = ui.Fit(hint, "", 34, Ui.Middle, Vector2.zero, Ui.Paper, 490f);

        talk = ui.Block(ui.Root, Ui.Bottom, new Vector2(0f, -50f), new Vector2(1240f, 236f), Ui.Night, Ui.SteelDark);
        who = ui.Label(talk, "", 34, Ui.TopLeft, new Vector2(30f, 14f), Ui.Mustard);
        ui.Label(talk, "Enter to say it, Esc to leave", 22, Ui.TopRight, new Vector2(-30f, 22f), Ui.Steel, false, TextAnchor.UpperRight, 500f);
        var field = ui.Fill(talk, Ui.Top, new Vector2(0f, 64f), new Vector2(1180f, 64f), Ui.Paper);
        field.raycastTarget = true;
        input = field.gameObject.AddComponent<InputField>();
        input.textComponent = ui.Label(field.transform, "", 30, Ui.Middle, Vector2.zero, Ui.Ink, false, TextAnchor.MiddleLeft, 1140f);
        input.textComponent.supportRichText = false;
        input.textComponent.horizontalOverflow = HorizontalWrapMode.Wrap;
        var ghost = ui.Label(field.transform, "Say anything", 30, Ui.Middle, Vector2.zero, Ui.Steel, false, TextAnchor.MiddleLeft, 1140f);
        (input.placeholder, input.characterLimit) = (ghost, 160);
        (input.customCaretColor, input.caretColor, input.caretWidth) = (true, Ui.Pink, 3);
        for (int i = 0; i < 3; i++)
        {
            int k = i;
            openers.Add(ui.Button(talk, "", Ui.TopLeft, new Vector2(30f + i * 398f, 150f), Ui.Pink, Ui.Paper, () => Ask(openers[k].label.text), 384f, 62f));
        }

        mind = ui.Block(ui.Root, Ui.TopRight, new Vector2(-40f, 40f), new Vector2(560f, 440f), Ui.Night, Ui.SteelDark);
        ui.Label(mind, "What just happened", 32, Ui.TopLeft, new Vector2(24f, 12f), Ui.Cyan);
        thoughts = ui.Lines(mind, "Talk to somebody.", 24, Ui.TopLeft, new Vector2(24f, 62f), Ui.Paper, new Vector2(512f, 364f));
        ui.KeyHint(ui.Root, "TAB", "thoughts", Ui.TopRight, new Vector2(-40f, 510f));

        ending = ui.Screen("Ending");
        ui.Dim(ending, 0.72f);
        ui.Label(ending, "The diner stays open", 96, Ui.Middle, new Vector2(0f, -120f), Ui.Mustard, true, TextAnchor.MiddleCenter, 1600f);
        ui.Lines(ending, "Mr. Dill signed, and you found out who called him.", 40, Ui.Middle, Vector2.zero, Ui.Paper, new Vector2(1300f, 70f), TextAnchor.MiddleCenter);
        ui.Button(ending, "Keep talking", Ui.Middle, new Vector2(0f, 130f), Ui.Pink, Ui.Paper, () => { ending.gameObject.SetActive(false); });
        ending.gameObject.SetActive(false);
        talk.gameObject.SetActive(false);
    }

    void Update()
    {
        bool panel = mind.gameObject.activeSelf;
        foreach (var b in bubbles) b.Value.Tick(b.Key.Thinking, panel ? 610f : 0f);
        rig.Side = panel && partner ? 1.3f : 0f;
        status.text = model ? model.Status : "";
        if (Controls.Thoughts) mind.gameObject.SetActive(!mind.gameObject.activeSelf);
        if (over && ending.gameObject.activeSelf) return;
        if (partner) Talking(); else Walking();
    }

    void Walking()
    {
        near = null;
        float best = TalkRange;
        foreach (var n in world.Npcs)
        {
            float d = Vector3.Distance(n.transform.position, janitor.transform.position);
            if (d < best) (best, near) = (d, n);
        }
        var held = world.World.HeldBy(Story.Player);
        hint.gameObject.SetActive(near || held != null);
        prompt.text = string.Join("     ", new[] { near ? $"E   Talk to {near.Persona.name}" : null, held != null ? $"Q   Put down the {held.name}" : null }.Where(t => t != null));
        if (held != null && Controls.Drop) Drop(held);
        // The key that opens the conversation is released before the field gets the focus, or it would be typed in it.
        if (near && Controls.Talk) Open(near);
    }

    void Drop(Thing held)
    {
        var at = janitor.transform.position;
        var place = world.World.Things.Where(t => t.kind == Kind.Fixture && t.surface && !t.Closed).OrderBy(t => (t.x - at.x) * (t.x - at.x) + (t.z - at.z) * (t.z - at.z)).First();
        if (world.Do(Story.Player, new Step(Verb.Put, place.id, held.id)) != null) prompt.text = "Get closer to a table";
    }

    void Open(Npc n)
    {
        partner = n;
        n.Stop();
        n.Face(janitor.transform.position);
        janitor.CanMove = false;
        janitor.Look(n.transform.position);
        rig.Partner = n.transform;
        who.text = n.Persona.name;
        input.text = "";
        hint.gameObject.SetActive(false);
        list.gameObject.SetActive(false);
        talk.gameObject.SetActive(true);
        var lines = Story.Openers(n.Id, world.World.Flags.Contains(Story.Signed));
        for (int i = 0; i < openers.Count; i++) openers[i].label.text = lines[i];
        leave = 0f;
        StartCoroutine(Focus());
    }

    System.Collections.IEnumerator Focus()
    {
        yield return null;
        input.ActivateInputField();
    }

    public void Close()
    {
        partner = null;
        rig.Partner = null;
        janitor.CanMove = true;
        list.gameObject.SetActive(true);
        talk.gameObject.SetActive(false);
        EventSystem.current.SetSelectedGameObject(null);
    }

    void Talking()
    {
        input.interactable = !partner.Thinking;
        foreach (var b in openers) b.interactable = !partner.Thinking;
        if (Controls.Leave) { Close(); return; }
        if (Controls.Send && input.text.Trim().Length > 0) Ask(input.text.Trim());
        // Once they set off to do something, let the player see it.
        if (!partner.Thinking && partner.Doing != null && (leave += Time.deltaTime) > 1.8f) Close();
    }

    public void Ask(string line)
    {
        if (!partner || !partner.Hear(Story.Player, line)) return;
        world.Say(Story.Player, line, partner);
        input.text = "";
        leave = 0f;
        if (partner.Id == "dill") { asked = true; Changed(); }
    }

    public void TalkTo(string id) { if (world.Npcs.FirstOrDefault(n => n.Id == id) is { } n) Open(n); }

    void Changed()
    {
        var up = Story.Advance(world.World);
        var w = world.World;
        if (w["jukebox"].on != music.isPlaying) { if (w["jukebox"].on) music.Play(); else music.Stop(); }
        if (up.Contains(Story.Signed))
        {
            var dill = world.Npcs.First(n => n.Id == "dill");
            bubbles[dill].Say("Everything seems to be in order. There, signed. Now, who wrote me that letter?", 7f);
            dill.Mind.Live(Time.timeAsDouble, "You signed the paper. The diner stays open.", 1f);
        }
        string Box(string flag, string text) => (w.Flags.Contains(flag) ? "<color=#2A8F60>Done:</color> " : "") + text;
        goals.text = w.Flags.Contains(Story.Signed) ? "Mr. Dill signed.\nFind out who wrote him the letter."
            : !asked ? "Mr. Dill has to sign his paper.\nAsk him what he needs."
            : string.Join("\n", Box(Story.Served, "Mr. Dill gets something to eat"), Box(Story.Safe, "The griddle is off"), Box(Story.Music, "There is music"));
    }

    void Think(Npc n, Turn t)
    {
        var a = t.Attempts.LastOrDefault();
        var lines = new List<string> { $"<color=#FFD14D>{n.Persona.name}</color> heard: {Plain(t.Heard)}" };
        foreach (var bad in t.Attempts.Where(x => !x.Clean))
            lines.Add($"<color=#FF4D8C>Stopped</color> {Plain(bad.Proposal?.ToString() ?? "a reply that isn't JSON")}: {Plain(bad.Verdict.Ok ? bad.Complaints[0].ToString() : bad.Verdict.Why)}");
        if (a != null && a.Clean) lines.Add($"<color=#1FC7D9>Allowed</color> {Plain(a.Proposal.ToString())}");
        if (t.Plan.Count > 0) lines.Add("<color=#1FC7D9>Plan</color> " + string.Join(" > ", t.Plan.Select(s => s.ToString())));
        if (t.Error != null) lines.Add("<color=#FF4D8C>Model error</color> " + Plain(t.Error));
        if (a != null) lines.Add($"First word {a.Reply.FirstTokenMs:0} ms, all of it {t.TotalMs:0} ms, checks {t.Attempts.Sum(x => x.CheckMs):0.0} ms");
        thoughts.text = string.Join("\n", lines);
    }

    /// What people and models write can't change the colors of the panel.
    static string Plain(string s) => s.Replace('<', '(').Replace('>', ')');

    void End()
    {
        if (over) return;
        over = true;
        StartCoroutine(Finish());
    }

    System.Collections.IEnumerator Finish()
    {
        yield return new WaitForSeconds(5f);
        Close();
        ending.gameObject.SetActive(true);
    }
}
