using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Dev check: play has no last hole. First builds holes 19-60 (boss every third hole, cards, signs, boss health), then
/// drives HoleManager's own loop from hole 18: sinks each hole, plays on at every offer, stops at StopAt and reads the
/// scorecard. Kept in Tools/Dev; copy into Assets/Scripts/Dev to run (DevBoot suite "Endless"). Writes
/// Temp/EndlessTest.txt and screenshots in Temp/PlaytestShots.
/// </summary>
public class EndlessTest : MonoBehaviour
{
    public int StopAt = 30;
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private readonly StringBuilder log = new StringBuilder();
    private CourseGenerator gen;
    private HoleManager manager;

    public void Begin() => StartCoroutine(Run());

    private void Check(string name, bool ok, string detail) => log.AppendLine($"{(ok ? "PASS" : "FAIL")} {name}: {detail}");

    private static T Get<T>(object from, string field) => (T)from.GetType().GetField(field, Any).GetValue(from);

    private string Sign() => FindObjectsOfType<TextMeshPro>().Where(t => t.transform.root.gameObject.activeInHierarchy && t.text.Contains("PAR "))
        .Select(t => t.text.Replace("\n", " | ")).FirstOrDefault() ?? "no sign";

    private IEnumerator Run()
    {
        gen = FindObjectOfType<CourseGenerator>();
        manager = FindObjectOfType<HoleManager>();
        Ball ball = FindObjectOfType<Ball>();
        ball.GetComponent<HealthController>().SetMaximumHealth(100000f, true);

        foreach (CourseDefinition course in Courses.All)
        {
            string wrong = string.Join(",", Enumerable.Range(1, 60).Where(h => (course.BossFor(h) != null) != (h % 3 == 0)));
            Check($"{course.id}: a boss every third hole", wrong == "", wrong == "" ? "1-60" : "wrong on " + wrong);
        }

        manager.StopAllCoroutines();
        ball.SetFrozen(true);
        ball.Teleport(new Vector2(-1000f, -1000f));
        List<string> names = new List<string>();
        HealthController hp = ball.GetComponent<HealthController>();
        gen.Generate(18);
        yield return null;
        float health18 = gen.EnemyHealthMultiplierFor(18), damage18 = hp.DifficultyMultiplier, boss18 = gen.BossArena.Contexts[0].Health;
        Check("Hole 18 as before", Mathf.Approximately(boss18, 5200f), $"boss {boss18:0}, enemy HP x{health18:0.00}, damage x{damage18:0.00}");
        string curve = "";
        float lastHealth = health18, lastDamage = 0f;
        bool rising = true;
        string bad = "", bosses = "", health = "";
        for (int hole = 19; hole <= 60; hole++)
        {
            LevelLayout layout = gen.Generate(hole);
            yield return null;
            bool boss = hole % 3 == 0;
            rising &= gen.EnemyHealthMultiplierFor(hole) > lastHealth && hp.DifficultyMultiplier > lastDamage;
            lastHealth = gen.EnemyHealthMultiplierFor(hole);
            lastDamage = hp.DifficultyMultiplier;
            if (hole % 5 == 0 || hole == 19 || hole == 28) curve += $" {hole}: HP x{lastHealth / health18:0.0} damage x{lastDamage / damage18:0.0};";
            string sign = Sign();
            if (layout == null || boss != (gen.BossArena != null) || (!boss && gen.Card == null) || gen.HoleName != "") bad += " " + hole;
            if (!sign.StartsWith($"HOLE {hole}  PAR {layout.Par}") || (sign.Contains("|") && !boss)) bad += $" sign '{sign}'";
            if (boss)
            {
                bosses += $" {hole}:{string.Join("+", gen.BossArena.Contexts.Select(c => c.Kind))}";
                health += $" {hole}:{gen.BossArena.Contexts[0].Health:0}";
            }
            else names.Add(gen.Card.Name);
        }

        Check("Holes 19-60 build, signs only have numbers", bad == "", bad == "" ? "42 holes" : bad);
        Check("Set pieces vary", names.Distinct().Count() >= 14, $"{names.Distinct().Count()} different in {names.Count}: {string.Join(", ", names)}");
        Check("Every hole is harder than the last", rising, "against hole 18," + curve);
        log.AppendLine("     bosses" + bosses);
        log.AppendLine("     boss health" + health);

        // The real loop, from hole 18.
        foreach (string wait in new[] { "resultHold", "fadeDuration" }) typeof(HoleManager).GetField(wait, Any).SetValue(manager, 0.1f);
        RunState.CurrentHole = 17;
        typeof(HoleManager).GetField("holeNumber", Any).SetValue(manager, 17);
        manager.StartCoroutine((IEnumerator)typeof(HoleManager).GetMethod("BeginNextHole", Any).Invoke(manager, null));
        List<string> offers = new List<string>(), labels = new List<string>(), strips = new List<string>();
        int shacks = 0, sunk = 0;
        bool shopOpen = false;
        string summary = null;
        float started = Time.realtimeSinceStartup, shotAt = 0f;
        while (summary == null && Time.realtimeSinceStartup - started < 240f)
        {
            yield return new WaitForSecondsRealtime(0.15f);
            int hole = Get<int>(manager, "holeNumber");
            if (ShopScreen.IsOpen != shopOpen)
            {
                shopOpen = ShopScreen.IsOpen;
                if (shopOpen) { shacks++; log.AppendLine($"     shack after hole {hole}"); }
            }

            string[] texts = FindObjectsOfType<TextMeshProUGUI>().Select(t => t.text ?? "").ToArray();
            if (texts.Contains("BACK TO CLUBHOUSE") || texts.Contains("NEXT"))
            {
                yield return new WaitForSecondsRealtime(0.8f);
                yield return Shot("EndlessSummary");
                summary = string.Join(" ", texts.Where(t => t.Contains("HOLES") || t.Contains("COMPLETE") || t == "19+"));
                break;
            }

            if (shopOpen) { Press("Leave"); continue; }
            if (texts.Contains("Play On"))
            {
                if (offers.Count == 0 || shotAt == 0f) { yield return new WaitForSecondsRealtime(0.8f); yield return Shot("EndlessOffer" + hole); }
                offers.Add(hole.ToString());
                Press(hole >= StopAt ? "Card 1" : "Card 2");
                yield return new WaitForSecondsRealtime(0.8f);
                continue;
            }

            GameObject board = GameObject.Find("Clipboard");
            if (board != null)
            {
                string strip = string.Join(" ", board.GetComponentsInChildren<TextMeshProUGUI>().Take(3).Select(t => t.text));
                if (!strips.Contains(strip))
                {
                    strips.Add(strip);
                    if (strips.Count == 1) { yield return new WaitForSecondsRealtime(1f); yield return Shot("EndlessFavor"); }
                }
            }

            if (ChoiceScreen.AnyOpen) { Press("Card 1"); continue; }
            if (!Get<bool>(manager, "transitioning") && hole > sunk)
            {
                sunk = hole;
                labels.Add(FindObjectsOfType<TextMeshProUGUI>().Select(t => t.text ?? "").FirstOrDefault(t => t.StartsWith("HOLE " + hole)) ?? "?");
                if (hole == 20 || hole == 21) { yield return new WaitForSecondsRealtime(0.5f); yield return Shot("EndlessHole" + hole); }
                ball.Teleport(new Vector2(-1000f, -1000f));
                manager.StartCoroutine((IEnumerator)typeof(HoleManager).GetMethod("FinishHole", Any).Invoke(manager, null));
            }
        }

        Check("Offers to stop", string.Join(",", offers) == "18,21,24,27,30", string.Join(",", offers));
        string[] played = RunState.Holes.Take(RunState.Holes.Count - 1)
            .Select(h => $"HOLE {h.Hole} PAR {h.Par}   STROKES {h.Strokes} {HoleManager.ScoreName(h.Strokes, h.Par).TrimEnd('!')}").ToArray();
        Check("Favor scorecards", strips.Count == 12 && strips.SequenceEqual(played), $"{strips.Count}, e.g. {strips.LastOrDefault()}");
        Check("Shacks", shacks == 2, $"{shacks} (18 and 24)");
        Check("HUD label", labels.Count == 13 && labels[0] == "HOLE 18/18" && labels[12] == "HOLE 30", string.Join(", ", labels));
        Check("Scorecard", summary != null && summary.Contains("RUN COMPLETE") && summary.Contains("13 HOLES") && summary.Contains("19+"), summary ?? "never came up");
        log.AppendLine("# done");
        File.WriteAllText("Temp/EndlessTest.txt", log.ToString());
    }

    private static void Press(params string[] names)
    {
        foreach (Button button in FindObjectsOfType<Button>())
        {
            TextMeshProUGUI label = button.GetComponentInChildren<TextMeshProUGUI>();
            if (names.Contains(button.name) || (label != null && names.Contains(label.text)))
            {
                button.onClick.Invoke();
                return;
            }
        }
    }

    private static IEnumerator Shot(string name)
    {
        ScreenCapture.CaptureScreenshot($"Temp/PlaytestShots/{name}.png");
        yield return new WaitForSecondsRealtime(0.4f);
    }
}
