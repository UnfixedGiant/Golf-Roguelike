using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Dev tool (kept in Tools/Dev; copy into Assets/Scripts/Dev, DevSuite "FavorTest" with BossTest so nothing is saved):
/// picks, rerolls and banishes favors on the clipboard through its real buttons, and checks that every text fits.
/// Results in Temp/FavorTest.txt, pictures in Temp/PlaytestShots/Favor*.png.
/// </summary>
public class FavorTest : MonoBehaviour
{
    private readonly StringBuilder log = new StringBuilder();
    private Ball ball;
    private HealthController health;
    private RunRewards rewards;

    public void Begin() => StartCoroutine(Run());

    private void Check(string name, bool ok, string detail)
    {
        log.AppendLine($"{(ok ? "PASS" : "FAIL")}  {name}: {detail}");
        File.WriteAllText("Temp/FavorTest.txt", log.ToString());
    }

    private static IEnumerator Wait(float seconds) { yield return new WaitForSecondsRealtime(seconds); }

    private static IEnumerator Shot(string name)
    {
        yield return null;
        ScreenCapture.CaptureScreenshot($"Temp/PlaytestShots/{name}.png");
        yield return null;
    }

    private static void Press(string button) => GameObject.Find(button).GetComponentInChildren<Button>().onClick.Invoke();

    /// <summary>The favors on the paper, top to bottom.</summary>
    private static List<FavorType> Showing()
    {
        List<FavorType> lines = new List<FavorType>();
        for (int i = 1; GameObject.Find($"Card {i}") != null; i++)
        {
            string text = "";
            foreach (TextMeshProUGUI t in GameObject.Find($"Card {i}").GetComponentsInChildren<TextMeshProUGUI>()) text += t.text + "|";
            foreach (FavorType type in System.Enum.GetValues(typeof(FavorType)))
                if (text.Contains(Favors.Name(type).ToUpperInvariant())) { lines.Add(type); break; }
        }
        return lines;
    }

    /// <summary>Texts on the clipboard that are wider than their box.</summary>
    private static string Spills()
    {
        string spills = "";
        foreach (TextMeshProUGUI t in GameObject.Find("Clipboard").GetComponentsInChildren<TextMeshProUGUI>())
        {
            t.ForceMeshUpdate();
            if (t.textBounds.size.x > t.rectTransform.rect.width + 1f) spills += $"{t.text} ({t.textBounds.size.x:0} in {t.rectTransform.rect.width:0}); ";
        }
        return spills;
    }

    private IEnumerator Look(string shot, string[] strip, params ChoiceScreen.Card[] cards)
    {
        StartCoroutine(ChoiceScreen.Shared.Choose("CHOOSE A FAVOR", null, cards, null, new ChoiceScreen.HandActions(), strip));
        yield return Wait(1.1f);
        string spills = Spills();
        Check("Fits: " + shot, spills == "", spills == "" ? $"{cards.Length} lines" : spills);
        yield return Shot(shot);
        Press("SKIP");
        yield return Wait(0.8f);
    }

    private IEnumerator Run()
    {
        ball = FindObjectOfType<Ball>();
        health = ball.GetComponent<HealthController>();
        rewards = FindObjectOfType<RunRewards>();
        RunState.AddRerolls(1 - RunState.Rerolls);
        while (RunState.Banishes > 1) RunState.UseBanish();
        if (RunState.Banishes == 0) RunState.AddBanishes(1);
        Favors.Apply(FavorType.ToughShell, ball, health);
        Favors.Apply(FavorType.ToughShell, ball, health);
        Favors.Apply(FavorType.ThickSkin, ball, health);

        // A real hand: reroll, banish, pick.
        StartCoroutine(rewards.FavorHand("HOLE 4", "PAR 5   STROKES 4", "BIRDIE"));
        yield return Wait(1.3f);
        List<FavorType> first = Showing();
        GameObject.Find("Card 2").GetComponent<ChoiceCard>().OnPointerEnter(null);
        yield return Wait(0.5f);
        yield return Shot("FavorHand");
        Press("REROLL");
        yield return Wait(1f);
        List<FavorType> second = Showing();
        Check("Reroll", first.Count == 3 && second.Count == 3 && !second.Exists(first.Contains) && RunState.Rerolls == 0,
              $"{string.Join(", ", first)} > {string.Join(", ", second)}");

        int fresh = second.FindIndex(t => RunState.FavorStacks(t) == 0);
        Press("BANISH");
        yield return Wait(0.2f);
        yield return Shot("FavorBanish");
        Press($"Card {fresh + 1}");
        yield return Wait(0.25f);
        yield return Shot("FavorStruck");
        yield return Wait(0.6f);
        List<FavorType> left = Showing();
        Check("Banish", left.Count == 2 && !left.Contains(second[fresh]) && RunState.IsBanished(second[fresh]) && RunState.Banishes == 0,
              $"{second[fresh]} gone, {string.Join(", ", left)} left");

        int before = RunState.FavorStacks(left[1]), other = RunState.FavorStacks(left[0]);
        Press("Card 2");
        yield return Wait(0.4f);
        yield return Shot("FavorPicked");
        yield return Wait(1f);
        Check("Pick", !ChoiceScreen.AnyOpen && RunState.FavorStacks(left[1]) == before + 1 && RunState.FavorStacks(left[0]) == other && !rewards.Busy,
              $"{left[1]} {before} > {RunState.FavorStacks(left[1])}");

        // Every favor's text, four to a page (the Caddie upgrade), Epic ones having the longest names.
        FavorType[] all = (FavorType[])System.Enum.GetValues(typeof(FavorType));
        ChoiceScreen.Card[] Page(int from, int count, CardRarity rarity)
        {
            ChoiceScreen.Card[] cards = new ChoiceScreen.Card[count];
            for (int i = 0; i < count; i++) cards[i] = Favors.Card(all[(from + i) % all.Length], ball, health, i % 2 == 0 ? rarity : CardRarity.Common);
            return cards;
        }
        yield return Look("FavorFour", new[] { "HOLE 18", "PAR 12   STROKES 15", "TRIPLE BOGEY" }, Page(0, 4, CardRarity.Epic));
        yield return Look("FavorFour2", new[] { "A SIDE ROOM'S REWARD", "", "" }, Page(4, 4, CardRarity.Rare));
        yield return Look("FavorThree", new[] { "FROM THE CADDIE SHACK", "", "" }, Page(7, 3, CardRarity.Epic));

        log.AppendLine("# done");
        File.WriteAllText("Temp/FavorTest.txt", log.ToString());
    }
}
