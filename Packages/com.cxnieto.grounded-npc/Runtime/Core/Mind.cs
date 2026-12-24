using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace GroundedNpc
{
    /// Everything that happened in one answer, so it can be shown on screen or measured.
    public sealed class Turn
    {
        public string Say = "", Heard = "", Speaker = "";
        public Step Goal;
        public List<Step> Plan = new List<Step>();
        public Ruling Ruling;
        /// The model's words didn't pass, and the character said one of its own lines.
        public bool Fallback;
        public string Error;
        public readonly List<Attempt> Attempts = new List<Attempt>();
        public double TotalMs;
    }

    public sealed class Attempt
    {
        public Reply Reply;
        public Proposal Proposal;
        public Verdict Verdict;
        public List<Complaint> Complaints = new List<Complaint>();
        /// Judging and planning, without the model.
        public double CheckMs;
        public bool Clean => Verdict.Ok && Complaints.Count == 0;
    }

    /// One character's head. Hear runs away from the main thread and only touches copies of the world.
    public sealed class Mind
    {
        /// The window drops old lines in blocks, because dropping one per turn would change the start of the prompt every time and the server would read it all again.
        const int Window = 12, Drop = 6, Recalled = 4;

        public readonly Persona Me;
        public readonly Knowledge Knows = new Knowledge();
        public Memory Memory;
        readonly Canon canon;
        readonly List<Exchange> history = new List<Exchange>();
        readonly List<Moment> inWindow = new List<Moment>();

        public ILanguageModel Model { get; set; }
        public Grip Grip { get; set; } = Grip.Ids;
        /// How many times the model can try again after a bad answer.
        public int Retries { get; set; } = 1;
        /// Off only to measure what it adds.
        public bool Recall { get; set; } = true;

        public Mind(Persona me, Canon canon, ILanguageModel model, Memory memory = null)
        {
            (Me, this.canon, Model, Memory) = (me, canon, model, memory ?? new Memory());
        }

        /// Something it lived through that isn't talk.
        public void Live(double now, string what, float weight = 0.6f) => Memory.Add(now, "", what, weight);

        /// The caller gives copies: the scene as it is, and what this character knew when it was spoken to.
        public async Task<Turn> Hear(string speaker, string heard, World scene, World known, double now, CancellationToken cancel = default)
        {
            var clock = Stopwatch.StartNew();
            var turn = new Turn { Heard = heard, Speaker = speaker };
            var recalled = Recall ? Memory.Recall(heard, now, Recalled, inWindow) : new List<Moment>();
            string correction = null;
            for (int i = 0; i <= Retries; i++)
            {
                var a = new Attempt();
                try { a.Reply = await Model.Ask(Prompter.Build(Me, canon, scene, known, history, recalled, speaker, heard, Grip, correction), cancel).ConfigureAwait(false); }
                catch (OperationCanceledException) when (cancel.IsCancellationRequested) { throw; }
                catch (Exception e) { turn.Error = e.Message; break; }
                turn.Attempts.Add(a);
                var check = Stopwatch.StartNew();
                a.Proposal = Proposal.Parse(a.Reply.Text);
                a.Verdict = Judge.Rule(a.Proposal, scene, known, canon, Me.id);
                if (a.Proposal != null) a.Complaints = SpeechGuard.Check(a.Proposal.Say, scene, canon);
                // Small models read their instructions out loud.
                foreach (var own in new[] { "You are " + Me.name, correction })
                    if (own != null && a.Proposal?.Say.IndexOf(own, StringComparison.OrdinalIgnoreCase) >= 0) a.Complaints.Add(new Complaint(Fault.OutOfCharacter, own));
                a.CheckMs = check.Elapsed.TotalMilliseconds;
                if (a.Clean) break;
                correction = a.Verdict.Ok ? Explain(a.Complaints[0]) : a.Verdict.Why;
            }
            Decide(turn);
            Remember(turn, now);
            turn.TotalMs = clock.Elapsed.TotalMilliseconds;
            return turn;
        }

        /// The correction never repeats the secret: the model hasn't been told it, and this isn't the moment.
        static string Explain(Complaint c) => c.Fault switch
        {
            Fault.Secret => "you can't talk about that",
            Fault.Invented => $"there is no {c.Word} here",
            Fault.OutOfCharacter => "you broke character",
            Fault.Rambling => "you repeated yourself",
            _ => "you said nothing"
        };

        void Decide(Turn turn)
        {
            var last = turn.Attempts.LastOrDefault();
            if (last == null) { (turn.Say, turn.Fallback, turn.Ruling) = (Me.shrug, true, Ruling.BadFormat); return; }
            turn.Ruling = last.Verdict.Ruling;
            if (last.Clean) { (turn.Say, turn.Goal, turn.Plan) = (last.Proposal.Say, last.Verdict.Goal, last.Verdict.Plan); return; }
            // Words that promise an action that won't happen are as bad as the action, so both go.
            turn.Fallback = true;
            turn.Say = last.Verdict.Ruling switch
            {
                Ruling.NotInScene or Ruling.NotKnown => Me.unknown,
                Ruling.AgainstStory or Ruling.Impossible or Ruling.WrongUse => Me.cant,
                _ => Me.shrug
            };
        }

        void Remember(Turn t, double now)
        {
            inWindow.Add(Memory.Add(now, t.Speaker, t.Heard, 0.5f));
            inWindow.Add(Memory.Add(now, Me.name, t.Say, 0.2f));
            history.Add(new Exchange { Speaker = t.Speaker, Heard = t.Heard, Reply = Json.Write(Written(t)) });
            if (history.Count <= Window) return;
            history.RemoveRange(0, Drop);
            inWindow.RemoveRange(0, Drop * 2);
        }

        static Dictionary<string, object> Written(Turn t)
        {
            var o = new Dictionary<string, object> { ["action"] = t.Goal.Verb == Verb.Wait ? "none" : Verbs.Name(t.Goal.Verb) };
            if (t.Goal.Object != null) o["object"] = t.Goal.Object;
            if (t.Goal.Target != null && t.Goal.Verb != Verb.Take) o["target"] = t.Goal.Target;
            o["say"] = t.Say;
            return o;
        }
    }
}
