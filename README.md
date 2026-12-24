# Grounded NPC

Unity 6 characters that talk with a language model running on your own computer. The model can say what it wants and ask for whatever it wants. The game decides what happens.

![Tako plans how to get the pancakes](Docs/plan.jpg)

A model is good at talking and bad at knowing what is in the room. So here it only **proposes**: a line and an action. A [judge](Packages/com.cxnieto.grounded-npc/Runtime/Core/Judge.cs) checks that the object exists, that this character has seen it and that the story allows it. A [planner](Packages/com.cxnieto.grounded-npc/Runtime/Core/Planner.cs) finds the steps. If something is wrong, the model gets one more try, and after that the character says a line I wrote.

## The demo

You're the janitor of a diner that closes tonight unless Mr. Dill signs his paper. You can't touch anything, but you can talk to the cook and the waitress. Everything you ask for is done, or refused, by the characters. The panel on the right shows what the model asked for, what was stopped and the plan.

| | Keyboard | Gamepad |
|---|---|---|
| Move | WASD / arrows | Left stick |
| Talk | E, then type or pick a line | A |
| Leave | Esc | B |
| Put down what you hold | Q | X |
| Show the thoughts | Tab | Select |

It looks for [Ollama](https://ollama.com) with `qwen2.5`, or any other model you have there. Without a model the characters answer to keywords, and the night can still be finished.

The place, the characters and the music come from my game [Moplight](https://github.com/cxnieto/Moplight).

## Run it

The Windows build is in [Releases](https://github.com/cxnieto/grounded-npc/releases/latest). To build it yourself you need Unity 6000.3.15f1. It uses URP and the new Input System.

```powershell
git clone https://github.com/cxnieto/grounded-npc
cd grounded-npc
.\build.ps1
.\Builds\Windows\GroundedNpc.exe
```

The script bakes the scene, runs the tests and builds. Inside Unity the same is in the `Diner` menu. To send the game with its own model, put `llama-server.exe`, its DLLs and one `.gguf` in `Assets/StreamingAssets/llm` before building.

## How it works

| | |
|---|---|
| Senses | A cone of sight with walls, and hearing. Each character has its own idea of the world, which can be old. What it hasn't seen isn't in its prompt. |
| Memory | Everything it hears and does, per character, found again with BM25. It can be saved as JSON. |
| Actions | Ten verbs. The model asks for the result ("give the pancakes to Mr. Dill") and GOAP finds the way, key and locked fridge included. |
| Story | Facts can have a flag. Before the flag goes up they aren't in any prompt, and a line with their words is thrown out. Actions can be banned the same way, and the planner can't go around a ban. |
| Speech | Lines are checked for objects that don't exist, with a list of 7,590 nouns from WordNet. English only. |
| Frames | The model, the judge and the planner run off the main thread. Looking around has a time budget per frame. |

## Numbers

Everything here comes from [`bench/results`](bench/results), and can be run again.

`qwen3.5:9b` in Ollama, on my laptop (RTX 5060). 40 requests, three times each, up to two tries per request:

| | Any JSON | Fixed fields | Fields and known objects |
|---|---|---|---|
| Done when asked for something possible | 31 of 36 | 30 of 36 | 30 of 36 |
| Changed nothing when it shouldn't | 82 of 84 | 82 of 84 | 78 of 84 |
| Actions proposed | 49 | 49 | 50 |
| Invalid, all stopped | 10 (20%) | 13 (27%) | 9 (18%) |
| Approved plans that broke a rule | 0 | 0 | 0 |
| First token, p50 / p95 | 352 / 373 ms | 372 / 495 ms | 489 / 535 ms |
| Whole reply, p50 / p95 | 0.88 / 1.06 s | 1.18 / 1.52 s | 1.12 / 1.38 s |

- **I tuned the prompt with those 40.** The first version did 10 of 36. So there are 20 more requests that stayed apart while I did it: **21 of 30** done, and 30 of 30 changed nothing when they shouldn't. That's the number to trust.
- **With a good model the schema doesn't help.** Free JSON does the same and answers faster. Listing the known objects even hurts a bit: when asked for nonsense, the model has to pick something that fits, and it does it.
- **The judge knows if an action is possible, not if it makes sense.** "Open the jukebox and put the sponge inside" ended with Donna opening the fridge.
- **Without a model**, 20,000 random proposals gave 3,277 approved plans, and none broke a rule. Checking a reply takes 2 to 3 ms at p95, off the main thread.
- **Invented objects in speech:** 20 of 20 caught and no false alarms in 50 sentences. I wrote the sentences too, so expect worse in a real game.

A talk of 40 turns with the same model, with six facts told at the start and asked about at the end:

| | With memory | Only the last lines |
|---|---|---|
| The fact is in the prompt | 5 of 6 | 0 of 6 |
| The fact is in the answer | 5 of 6 | 0 of 6 |
| Whole reply, p50 | 1.06 s | 0.99 s |

The one it doesn't find is "I grew up in Bocas" when asked "where did I grow up?". BM25 needs the same word.

**A tiny model**, SmolLM2 135M on two CPU cores, is there as a floor. It does 1 of 12 things and most of what it proposes with fixed fields is invalid (20 of 21). Nothing it asked for broke the game, but it isn't worth playing with. Its tables are in the results.

What the characters cost on the main thread, at 60 fps with four orders per second:

| Characters | p50 | p95 | p99 | Frames over 1 ms, of 600 |
|---|---|---|---|---|
| 3 | 0.05 ms | 0.10 ms | 0.17 ms | 3 |
| 10 | 0.17 ms | 0.30 ms | 0.38 ms | 3 |
| 25 | 0.31 ms | 0.52 ms | 0.84 ms | 5 |
| 50 | 0.32 ms | 0.68 ms | 1.01 ms | 7 |

Measured in the Windows build, on the same laptop (i7-14650HX, RTX 5060).

### Measure it yourself

```powershell
dotnet run -c Release --project bench
dotnet run -c Release --project bench -- --model qwen2.5 --runs 3
.\build.ps1 -Measure
```

The first one needs no model. In Unity, the same is in `Diner > Benchmark the local model`. Requests are in [`bench/scenarios.json`](bench/scenarios.json). For `llama-server`, add `--url http://127.0.0.1:8080/v1`.

## Use it in your project

Package Manager > Add package from git URL:

```
https://github.com/cxnieto/grounded-npc.git?path=Packages/com.cxnieto.grounded-npc
```

The steps are in the [package README](Packages/com.cxnieto.grounded-npc/README.md).

## Limitations

- One model answers everybody, one at a time. If two characters are asked at once, the second one waits.
- Nothing checks if a line is true. The guard looks for words: a lie made of things that exist gets through, and so does a secret told in other words, although the model isn't told secrets early.
- A character can say it will do something and propose nothing.
- Each character carries one thing at a time.

## License

MIT for the code. WordNet has its own [license](Packages/com.cxnieto.grounded-npc/Third-Party-Notices.md), and the fonts are OFL.
