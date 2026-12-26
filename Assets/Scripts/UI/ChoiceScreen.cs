using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static UiKit;

/// <summary>
/// Full-screen picker built at runtime, in the HUD's pixel style: a dimmed backdrop, a title and
/// a row of cards (blessings on level-up, the bonus-holes choice), relics or favors (FavorClipboard), or a
/// results panel with one button (end of run). The game is paused (timeScale 0) while it is open;
/// everything animates on unscaled time. Number keys 1-3 pick a card; Enter or Space presses the
/// results button. One screen is shared by everything (ChoiceScreen.Shared).
///
/// Level-ups and favor picks also get a bar of buttons under the cards (<see cref="HandActions"/>):
/// Reroll (R) deals a new full hand, Banish (B, then pick a NEW card) takes that card out of the
/// pool for the rest of the run and leaves its slot empty (the hand shrinks until a reroll), Skip (S)
/// takes nothing for a little gold. Reroll and Banish spend charges kept in RunState.
///
/// Cards are layered pixel art from CardStyle (Resources/CardStyle): a dark base, an accent layer
/// tinted with the card's colour, an icon in the socket, level pips and a hover glow. Text and
/// pips are placed in art pixels (CardArt) so they line up with the art at ArtScale.
/// </summary>
public class ChoiceScreen : MonoBehaviour
{
    public struct Card
    {
        public string Title;
        public string Body;
        /// <summary>Shown at the bottom when the card has no level pips (MaxLevel 0).</summary>
        public string Footer;
        public Color Accent;
        /// <summary>12x12 icon for the socket (optional).</summary>
        public Sprite Icon;
        /// <summary>Small label under the title, e.g. "FIRE BLESSING" (optional).</summary>
        public string Tag;
        /// <summary>Current level or stacks; picking the card fills the next pip.</summary>
        public int Level;
        /// <summary>Number of pips; 0 shows Footer instead.</summary>
        public int MaxLevel;
        /// <summary>A filler (Second Wind, Water Break): not in any pool, so it can't be banished.</summary>
        public bool Fixed;
        /// <summary>Rare and Epic cards get a coloured rim and a corner badge; Epic cards also shine.</summary>
        public CardRarity Rarity;
        /// <summary>Levels the pick adds (blinking pips): 1 unless a Rare or Epic blessing says otherwise.</summary>
        public int Gain;
        /// <summary>A blessing evolution: the prismatic rim, the EVO badge and the shine.</summary>
        public bool Evolved;
        /// <summary>A legendary blessing: its own gold rim and badge, and the shine.</summary>
        public bool Legendary;
        /// <summary>A relic: no card, the object itself floats in its light (see <see cref="DrawRelic"/>).</summary>
        public bool Relic;
        /// <summary>A favor: the value it changes, before and after, e.g. "90%" and "80%" (null: none).</summary>
        public string Now, Next;

        /// <summary>Not owned yet (the NEW badge). Only these can be banished: upgrades to what you have can't.</summary>
        public bool IsNew => !Fixed && MaxLevel > 0 && Level == 0;

        public Card(string title, string body, string footer, Color accent)
        {
            Title = title;
            Body = body;
            Footer = footer;
            Accent = accent;
            Icon = null;
            Tag = null;
            Level = 0;
            MaxLevel = 0;
            Fixed = false;
            Rarity = CardRarity.Common;
            Gain = 1;
            Evolved = false;
            Legendary = false;
            Relic = false;
            Now = Next = null;
        }
    }

    /// <summary>
    /// What else a hand of cards allows besides a pick (level-ups and favors). Leave a delegate null
    /// to leave its button out.
    /// </summary>
    public class HandActions
    {
        /// <summary>Deal a whole new hand (Reroll).</summary>
        public Func<List<Card>> Reroll;
        /// <summary>Would a reroll show anything new? (Not when the pool has nothing but the cards showing.)</summary>
        public Func<bool> CanReroll;
        /// <summary>Banish card i (a NEW card) from its pool for the rest of the run; returns null to drop the card, or a filler to show in its place when it was the last one.</summary>
        public Func<int, Card?> Banish;
        /// <summary>Offer Skip: take nothing and get SkipGold.</summary>
        public bool Skip = true;
    }

    /// <summary>Gold for skipping a hand.</summary>
    public const int SkipGold = 3;

    public static readonly Color Gold = new Color32(0xfb, 0xf2, 0x36, 0xff);
    public static readonly Color Good = new Color32(0x99, 0xe5, 0x50, 0xff);
    public static readonly Color Bad = new Color32(0xd9, 0x57, 0x63, 0xff);
    public static readonly Color Ice = new Color32(0xcb, 0xdb, 0xfc, 0xff);
    public static readonly Color Orange = new Color32(0xdf, 0x71, 0x26, 0xff);
    public static readonly Color Sky = new Color32(0x63, 0x9b, 0xff, 0xff);
    public static readonly Color Cream = new Color32(0xee, 0xc3, 0x9a, 0xff);
    public static readonly Color Steel = new Color32(0x9b, 0xad, 0xb7, 0xff);
    public static readonly Color Cyan = new Color32(0x5f, 0xcd, 0xe4, 0xff);
    public static readonly Color Magenta = new Color32(0xd7, 0x7b, 0xba, 0xff);
    public static readonly Color Violet = new Color32(0x9a, 0x5f, 0xc8, 0xff);

    private static readonly Color Dim = new Color(0.07f, 0.05f, 0.09f, 0.72f);
    public static readonly Color Panel = new Color32(0x1c, 0x13, 0x1a, 0xf0);
    private static readonly Color ButtonColour = new Color32(0x37, 0x94, 0x6e, 0xff);
    public static readonly Color Muted = new Color(1f, 1f, 1f, 0.45f);

    // Card art is 34x54 (a 32x52 card plus a 1px glow margin); 9 screen px per art px keeps it
    // crisp at 1080p. These match card_layers() in Tools/ArtGen/generate_art.py.
    public const float ArtScale = 9f;
    private static readonly Vector2 CardArt = new Vector2(34f, 54f);
    private static readonly Vector2 CardSize = CardArt * ArtScale;
    private const int MaxPips = 5;           // what fits on the card's footer
    private const float HintHeight = 56f;    // the [1] key hint under each card

    // Relics: 12x12 icons in 28x28 rays on one pixel grid, with their text under the light.
    private const float RelicScale = 15f;
    private static readonly Vector2 RelicSize = new Vector2(440f, 500f);
    private const float RelicCentre = 130f, RelicText = 310f; // from the slot's top
    private static readonly Color RelicDim = new Color(0.07f, 0.05f, 0.09f, 0.94f); // nothing else is behind the text

    private static ChoiceScreen shared;

    private TMP_FontAsset font;
    private CardStyle style;
    private RectTransform content;
    private CanvasGroup contentGroup;
    private TextMeshProUGUI titleText;
    private TextMeshProUGUI subtitleLabel;
    // The heading's edges, as parts of the screen's height.
    private const float TitleTop = 0.92f, TitleBottom = 0.80f, SubtitleBottom = 0.74f;

    public bool IsOpen { get; private set; }

    /// <summary>Is the shared screen showing something? (Doesn't create one.)</summary>
    public static bool AnyOpen => shared != null && shared.IsOpen;

    /// <summary>The scene's choice screen, created on first use.</summary>
    public static ChoiceScreen Shared
    {
        get
        {
            if (shared == null)
            {
                shared = Create(CardStyle.Default.font);
            }

            return shared;
        }
    }

    public static ChoiceScreen Create(TMP_FontAsset font)
    {
        GameObject go = new GameObject("Choice Screen");
        AddOverlayCanvas(go, 200); // over the HUD (50) and level-up cards (0), under the fader (500)
        go.AddComponent<GraphicRaycaster>();

        ChoiceScreen screen = go.AddComponent<ChoiceScreen>();
        screen.style = CardStyle.Default;
        screen.font = font != null ? font : screen.style.font;
        if (shared == null)
        {
            shared = screen;
        }

        return screen;
    }

    // ------------------------------------------------------------------ cards

    /// <summary>
    /// Show the cards and wait for a pick. <paramref name="chosen"/> gets the card's index in the hand
    /// as it is when picked (rerolls and banishes change it), or -1 if the hand was skipped.
    /// <paramref name="actions"/> adds the Reroll / Banish / Skip bar. With a <paramref name="clipboard"/> (the three
    /// texts on its green strip) the hand is a list of lines on it, not cards.
    /// </summary>
    public IEnumerator Choose(string title, string subtitle, IList<Card> cards, Action<int> chosen, HandActions actions = null,
                              string[] clipboard = null)
    {
        Open(title, subtitle);
        List<Card> hand = new List<Card>(cards);
        List<ChoiceCard> built = new List<ChoiceCard>();
        int picked = -1;
        int clicked = -1;
        bool skipped = false;
        bool banishing = false;

        // Raised a little when the action bar sits underneath, which must stay clear of the XP bar.
        float rowY = actions != null ? 0.44f : 0.42f;
        if (hand.Exists(c => c.Relic))
        {
            rowY = 0.4f; // the light stays clear of the subtitle
            content.GetComponent<Image>().color = RelicDim;
        }

        RectTransform row;
        if (clipboard != null)
        {
            Place(titleText.rectTransform, 0f, 0.88f, 1f, 0.965f); // over the clip
            row = FavorClipboard.Build(content, font, clipboard);
        }
        else
        {
            row = CardRow(rowY);
        }

        float lineHeight = FavorClipboard.LineHeight(hand.Count);
        ChoiceCard Deal(Card data, int index, float delay)
        {
            ChoiceCard card = clipboard != null ? BuildLine(row, data, index + 1, lineHeight) : BuildCard(row, data, index + 1);
            card.GetComponent<Button>().onClick.AddListener(() =>
            {
                if (clicked < 0 && card.Interactable)
                {
                    clicked = built.IndexOf(card);
                }
            });
            card.Appear(delay, index);
            return card;
        }

        void RefreshHints()
        {
            for (int i = 0; i < built.Count; i++)
            {
                built[i].name = $"Card {i + 1}"; // slots keep their names in step with the keys
                if (clipboard != null)
                {
                    built[i].Hint.text = banishing && !hand[i].IsNew ? "" : $"{i + 1}";
                    built[i].Hint.color = banishing ? FavorClipboard.Red : FavorClipboard.Soft;
                }
                else
                {
                    built[i].Hint.text = !banishing ? $"[{i + 1}]" : !hand[i].IsNew ? "" : $"[{i + 1}] BANISH";
                    built[i].Hint.color = banishing ? Bad : Muted;
                }
            }

            if (clipboard != null)
            {
                titleText.text = banishing ? "BANISH WHICH?" : title;
                titleText.color = banishing ? Bad : Color.white;
                return;
            }

            subtitleLabel.text = banishing ? "BANISH WHICH CARD?   [B] CANCEL" : subtitle;
            subtitleLabel.color = banishing ? Bad : Gold;
        }

        for (int i = 0; i < hand.Count; i++)
        {
            built.Add(Deal(hand[i], i, 0.12f + i * 0.07f));
        }

        ActionBar bar = actions != null ? BuildActionBar(actions) : null;

        while (picked < 0 && !skipped)
        {
            // Refreshed every frame: charges and whether anything can be banished change with the hand.
            bool canReroll = bar != null && bar.Reroll != null && RunState.Rerolls > 0 &&
                             (actions.CanReroll == null || actions.CanReroll());
            bool canBanish = bar != null && bar.Banish != null && RunState.Banishes > 0 && hand.Exists(c => c.IsNew);
            bar?.Refresh(canReroll, canBanish, banishing);

            for (int i = 0; i < built.Count && i < 9; i++)
            {
                bool key = Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i);
                if (key && built[i].Interactable)
                {
                    clicked = i;
                }
            }

            if (bar != null)
            {
                if (canReroll && bar.Pressed(bar.Reroll, KeyCode.R))
                {
                    RunState.UseReroll();
                    banishing = false;
                    foreach (ChoiceCard card in built)
                    {
                        card.Dismiss(false);
                    }

                    yield return new WaitForSecondsRealtime(0.22f);
                    foreach (ChoiceCard card in built)
                    {
                        Destroy(card.gameObject);
                    }

                    built.Clear();
                    hand = actions.Reroll();
                    for (int i = 0; i < hand.Count; i++)
                    {
                        built.Add(Deal(hand[i], i, i * 0.07f));
                    }

                    RefreshHints();
                    clicked = -1;
                    continue;
                }

                if (bar.Pressed(bar.Banish, KeyCode.B) && (canBanish || banishing))
                {
                    banishing = !banishing;
                    RefreshHints();
                }
                else if (banishing && (Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(1)))
                {
                    banishing = false;
                    RefreshHints();
                }

                if (bar.Skip != null && bar.Pressed(bar.Skip, KeyCode.S))
                {
                    skipped = true;
                    break;
                }
            }

            if (clicked >= 0 && clicked < built.Count)
            {
                int index = clicked;
                clicked = -1;
                if (!banishing)
                {
                    picked = index;
                    break;
                }

                if (hand[index].IsNew && RunState.UseBanish())
                {
                    banishing = false;
                    Card? replacement = actions.Banish(index);
                    ChoiceCard gone = built[index];
                    gone.Dismiss(false, true);
                    yield return new WaitForSecondsRealtime(clipboard != null ? 0.45f : 0.22f); // time to see it crossed out
                    int sibling = gone.transform.GetSiblingIndex();
                    Destroy(gone.gameObject);
                    if (replacement.HasValue)
                    {
                        hand[index] = replacement.Value;
                        built[index] = Deal(replacement.Value, index, 0f);
                        built[index].transform.SetSiblingIndex(sibling);
                    }
                    else
                    {
                        hand.RemoveAt(index);
                        built.RemoveAt(index);
                    }

                    RefreshHints();
                }
            }

            clicked = -1;
            yield return null;
        }

        for (int i = 0; i < built.Count; i++)
        {
            if (clipboard == null || i == picked) // the other lines stay on the paper
            {
                built[i].Dismiss(i == picked);
            }
        }

        bar?.Dismiss();
        if (skipped)
        {
            RunState.AddGold(SkipGold, GoldSource.Other);
        }

        yield return new WaitForSecondsRealtime(clipboard != null && !skipped ? 0.6f : 0.3f);
        yield return Close();
        chosen?.Invoke(skipped ? -1 : picked);
    }

    /// <summary>The centred row that cards and relics are dealt into, <paramref name="rowY"/> up the screen.</summary>
    private RectTransform CardRow(float rowY)
    {
        RectTransform row = NewRect("Cards", content);
        row.anchorMin = row.anchorMax = row.pivot = new Vector2(0.5f, rowY);
        HorizontalLayoutGroup layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 64f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;
        ContentSizeFitter fitter = row.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        return row;
    }

    // ------------------------------------------------------------------ reroll / banish / skip bar

    // The buttons are 9-sliced card-style art (Btn_Base, Btn_Rim in Resources/HudArt) at 6 screen px
    // per art px, with a 9x9 action icon.
    private const float ButtonScale = 6f;
    private static readonly Vector2 ButtonSize = new Vector2(340f, 84f);

    private class ActionBar
    {
        public CanvasGroup Group;
        public ActionButton Reroll;
        public ActionButton Banish;
        public ActionButton Skip;

        public bool Pressed(ActionButton button, KeyCode key)
        {
            if (button == null)
            {
                return false;
            }

            bool pressed = button.Clicked || Input.GetKeyDown(key);
            button.Clicked = false;
            return pressed;
        }

        public void Refresh(bool canReroll, bool canBanish, bool banishing)
        {
            if (Reroll != null)
            {
                Reroll.SetState(canReroll, false, $"x{RunState.Rerolls}");
            }

            if (Banish != null)
            {
                Banish.SetState(canBanish || banishing, banishing, $"x{RunState.Banishes}");
            }
        }

        public void Dismiss()
        {
            if (Group != null)
            {
                Group.alpha = 0f;
                Group.interactable = false;
            }
        }
    }

    private class ActionButton
    {
        public CanvasGroup Group;
        public Image Rim;
        public Color Accent;
        public TextMeshProUGUI Count;
        public bool Clicked;
        public bool Enabled = true;

        public void SetState(bool enabled, bool active, string count)
        {
            Enabled = enabled;
            Group.alpha = enabled ? 1f : 0.35f;
            if (Count != null)
            {
                Count.text = count;
            }

            // Active (banish mode): the rim blinks.
            bool lit = !active || Mathf.FloorToInt(Time.unscaledTime / 0.25f) % 2 == 0;
            Rim.color = lit ? Accent : Color.Lerp(Accent, Color.white, 0.6f);
        }
    }

    private ActionBar BuildActionBar(HandActions actions)
    {
        ActionBar bar = new ActionBar();
        RectTransform root = NewRect("Actions", content);
        root.anchorMin = root.anchorMax = root.pivot = new Vector2(0.5f, 0f);
        root.anchoredPosition = new Vector2(0f, 106f); // clear of the XP bar along the bottom
        HorizontalLayoutGroup layout = root.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 48f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;
        ContentSizeFitter fitter = root.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        bar.Group = root.gameObject.AddComponent<CanvasGroup>();

        if (actions.Reroll != null)
        {
            bar.Reroll = BuildActionButton(root, "REROLL", "R", "Act_Reroll", Sky);
        }

        if (actions.Banish != null)
        {
            bar.Banish = BuildActionButton(root, "BANISH", "B", "Act_Banish", Bad);
        }

        if (actions.Skip)
        {
            bar.Skip = BuildActionButton(root, "SKIP", "S", "Act_Skip", Gold);
            bar.Skip.Count.text = $"+{SkipGold}G";
        }

        StartCoroutine(FadeIn(bar.Group));
        return bar;
    }

    private ActionButton BuildActionButton(RectTransform parent, string label, string key, string iconName, Color accent)
    {
        HudArt art = HudArt.Default;
        ActionButton result = new ActionButton { Accent = accent };

        RectTransform slot = NewRect(label, parent);
        LayoutElement le = slot.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = ButtonSize.x;
        le.preferredHeight = ButtonSize.y;
        result.Group = slot.gameObject.AddComponent<CanvasGroup>();

        RectTransform face = NewRect("Face", slot);
        face.anchorMin = face.anchorMax = face.pivot = new Vector2(0.5f, 1f);
        face.sizeDelta = ButtonSize;
        Image baseImage = SlicedLayer(face, "Base", art.Find("Btn_Base"), Color.white);
        if (baseImage.sprite == null)
        {
            baseImage.color = Panel;
        }

        result.Rim = SlicedLayer(face, "Rim", art.Find("Btn_Rim"), accent);
        Button button = slot.gameObject.AddComponent<Button>();
        button.targetGraphic = baseImage;
        ColorBlock colours = button.colors;
        colours.highlightedColor = new Color(1.25f, 1.25f, 1.25f, 1f);
        colours.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        colours.colorMultiplier = 1.3f;
        button.colors = colours;
        baseImage.raycastTarget = true;
        button.onClick.AddListener(() =>
        {
            if (result.Enabled)
            {
                result.Clicked = true;
            }
        });

        Sprite iconSprite = art.Find(iconName);
        if (iconSprite != null)
        {
            Image icon = Layer(face, "Icon", iconSprite, Color.white);
            RectTransform r = icon.rectTransform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 0.5f);
            r.sizeDelta = new Vector2(9f, 9f) * ButtonScale;
            r.anchoredPosition = new Vector2(20f, 0f);
        }

        // The key in a muted bracket after the name: "REROLL [R]".
        TextMeshProUGUI text = Text(face, 36f, Color.white, TextAlignmentOptions.MidlineLeft, false);
        text.rectTransform.offsetMin = new Vector2(20f + 9f * ButtonScale + 14f, 0f);
        text.text = $"{label} <color=#{ColorUtility.ToHtmlStringRGBA(Muted)}><size=28>[{key}]</size></color>";

        result.Count = Text(face, 32f, accent, TextAlignmentOptions.MidlineRight, false);
        result.Count.rectTransform.offsetMax = new Vector2(-20f, 0f);
        return result;
    }

    /// <summary>A full-size 9-sliced layer at ButtonScale screen px per art px.</summary>
    public static Image SlicedLayer(RectTransform parent, string name, Sprite sprite, Color colour)
    {
        Image image = Layer(parent, name, sprite, colour);
        if (sprite != null)
        {
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 100f / (sprite.pixelsPerUnit * ButtonScale);
        }

        return image;
    }

    /// <summary>
    /// An empty, clickable slot of <paramref name="size"/> with its key hint. What's drawn goes on the card's Visual.
    /// </summary>
    private ChoiceCard BuildSlot(RectTransform parent, Vector2 size, int number)
    {
        RectTransform slot = NewRect($"Card {number}", parent);
        LayoutElement le = slot.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = size.x;
        le.preferredHeight = size.y;

        // Invisible hit area on the slot, so the card can move under the pointer without flicker.
        Image hit = slot.gameObject.AddComponent<Image>();
        hit.color = Color.clear;
        Button button = slot.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.targetGraphic = hit;

        ChoiceCard card = slot.gameObject.AddComponent<ChoiceCard>();
        card.Visual = NewRect("Visual", slot);
        card.Visual.anchorMin = card.Visual.anchorMax = card.Visual.pivot = new Vector2(0.5f, 1f);
        card.Visual.sizeDelta = size;
        card.Group = card.Visual.gameObject.AddComponent<CanvasGroup>();
        card.Group.blocksRaycasts = false;
        return card;
    }

    /// <summary>A favor's line on the clipboard.</summary>
    private ChoiceCard BuildLine(RectTransform parent, Card data, int number, float height)
    {
        ChoiceCard card = BuildSlot(parent, new Vector2(FavorClipboard.LineWidth, height), number);
        FavorClipboard.DrawLine(card, font, data, number, height);
        return card;
    }

    private ChoiceCard BuildCard(RectTransform parent, Card data, int number)
    {
        Vector2 size = data.Relic ? RelicSize : CardSize;
        ChoiceCard card = BuildSlot(parent, new Vector2(size.x, size.y + HintHeight), number);

        RectTransform face = NewRect("Face", card.Visual);
        face.anchorMin = face.anchorMax = face.pivot = new Vector2(0.5f, 1f);
        face.sizeDelta = size;

        TextMeshProUGUI hint = card.Hint = Text(card.Visual, 30f, Muted, TextAlignmentOptions.Center, false);
        hint.rectTransform.anchorMin = new Vector2(0f, 0f);
        hint.rectTransform.anchorMax = new Vector2(1f, 0f);
        hint.rectTransform.pivot = new Vector2(0.5f, 0f);
        hint.rectTransform.sizeDelta = new Vector2(0f, 44f);
        hint.text = $"[{number}]";

        if (data.Relic)
        {
            DrawRelic(face, data, card);
        }
        else
        {
            DrawCard(face, data, card);
        }

        return card;
    }

    /// <summary>A relic: its icon, large, in slowly turning light of its rarity's colour, and its text.</summary>
    private void DrawRelic(RectTransform face, Card data, ChoiceCard card)
    {
        Color colour = data.Rarity == CardRarity.Epic ? Rarity.EpicColour
                     : data.Rarity == CardRarity.Rare ? Rarity.RareColour : Cream;

        Image Art(string name, Sprite sprite, Color tint, float pixels)
        {
            Image image = Layer(face, name, sprite, tint);
            RectTransform rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.sizeDelta = Vector2.one * pixels * RelicScale;
            rect.anchoredPosition = new Vector2(0f, -RelicCentre);
            return image;
        }

        void Line(string text, float size, Color tint, float top, float bottom, bool wrap)
        {
            TextMeshProUGUI line = Text(face, size, tint, wrap ? TextAlignmentOptions.Top : TextAlignmentOptions.Center, wrap);
            line.rectTransform.offsetMin = new Vector2(0f, RelicSize.y - bottom);
            line.rectTransform.offsetMax = new Vector2(0f, -top);
            line.text = text;
        }

        card.RayFrames = System.Array.ConvertAll(new[] { 0, 1, 2, 3 }, i => HudArt.Default.Find($"RelicRays{i}"));
        card.Rays = Art("Rays", card.RayFrames[0], Color.Lerp(colour, Color.white, 0.35f), 28f);
        card.Icon = Art("Icon", data.Icon, Color.white, 12f).rectTransform;
        card.BobHeight = RelicScale;

        Line(data.Title, 44f, Color.white, RelicText, RelicText + 48f, false);
        Line(data.Footer, 28f, colour, RelicText + 48f, RelicText + 80f, false);
        Line(data.Body, 36f, Ice, RelicText + 86f, RelicSize.y, true);
    }

    private void DrawCard(RectTransform face, Card data, ChoiceCard card)
    {
        Image glow = Layer(face, "Glow", style.cardGlow, data.Accent);
        glow.color = new Color(data.Accent.r, data.Accent.g, data.Accent.b, 0f);
        Layer(face, "Base", style.cardBase, Color.white);
        Layer(face, "Header", style.cardHeader, HeaderTint(data.Accent));
        Layer(face, "Accent", style.cardAccent, data.Accent);

        Sprite rim = data.Evolved ? style.rimEvolved : style.Rim(data.Rarity);
        if (data.Legendary)
        {
            rim = HudArt.Default.Find("Card_RimLegendary");
        }

        if (rim != null)
        {
            Layer(face, "Rim", rim, Color.white);
        }

        Image shine = null;
        bool shines = data.Rarity == CardRarity.Epic || data.Evolved || data.Legendary;
        if (shines)
        {
            shine = Layer(face, "Shine", style.shine[0], Color.white);
            shine.enabled = false; // ChoiceCard shows it while a sweep runs
        }

        RectTransform icon = null;
        if (data.Icon != null)
        {
            Image iconImage = Layer(face, "Icon", data.Icon, Color.white);
            icon = iconImage.rectTransform;
            PlaceArt(icon, 11, 6, 22, 17);
        }

        TextMeshProUGUI title = Text(face, 40f, data.Accent, TextAlignmentOptions.Center, true);
        PlaceArt(title.rectTransform, 3, 23, 30, 30);
        title.fontSizeMin = 24f;
        title.lineSpacing = -12f; // two-line names stay clear of the tag
        title.text = data.Title;

        if (!string.IsNullOrEmpty(data.Tag))
        {
            Color tagColour = Color.Lerp(data.Accent, Panel, 0.35f);
            TextMeshProUGUI tag = Text(face, 22f, tagColour, TextAlignmentOptions.Center, false);
            PlaceArt(tag.rectTransform, 3, 31, 30, 32);
            tag.text = data.Tag;
        }

        TextMeshProUGUI body = Text(face, 28f, Ice, TextAlignmentOptions.Center, true);
        PlaceArt(body.rectTransform, 3, 33, 30, 44);
        body.fontSizeMin = 18f;
        body.text = data.Body;

        Image[] nextPips = null;
        if (data.MaxLevel > 0 && data.MaxLevel <= MaxPips)
        {
            nextPips = BuildPips(face, data);
        }
        else
        {
            int to = Mathf.Min(data.MaxLevel, data.Level + Mathf.Max(1, data.Gain));
            string footerText = data.MaxLevel > 0 ? $"LV {to}/{data.MaxLevel}" : data.Footer;
            TextMeshProUGUI footer = Text(face, 30f, Gold, TextAlignmentOptions.Center, false);
            PlaceArt(footer.rectTransform, 3, 46, 30, 50);
            footer.text = footerText;
        }

        if (data.MaxLevel > 0 && data.Level == 0)
        {
            Image badge = Layer(face, "New", style.badgeNew, Color.white);
            PlaceArt(badge.rectTransform, 20, -3, 37, 5); // pinned over the top-right corner
        }

        Sprite rarityBadge = data.Evolved ? style.badgeEvolved : style.RarityBadge(data.Rarity);
        if (rarityBadge != null)
        {
            Image badge = Layer(face, "Rarity", rarityBadge, Color.white);
            PlaceArt(badge.rectTransform, -3, -3, 15, 5); // the top-left corner, clear of NEW
        }

        if (data.Legendary)
        {
            Image badge = Layer(face, "Legendary", HudArt.Default.Find("Badge_Legendary"), Color.white);
            PlaceArt(badge.rectTransform, 2, -4, 31, 4); // across the top edge
        }

        card.Glow = glow;
        card.Icon = icon;
        card.NextPips = nextPips;
        card.Shine = shine;
        card.ShineFrames = style.shine;
        card.PipOn = style.pipFull;
        card.PipOff = style.pipEmpty;
    }

    /// <summary>
    /// The header band's colour: the accent darkened more the brighter it is, so a gold or ice
    /// card's header is as dark as an orange one's and the icon socket stands out on all of them.
    /// </summary>
    public static Color HeaderTint(Color accent)
    {
        float luminance = 0.299f * accent.r + 0.587f * accent.g + 0.114f * accent.b;
        float scale = Mathf.Clamp(0.5f / Mathf.Max(0.01f, luminance), 0.3f, 1f);
        return new Color(accent.r * scale, accent.g * scale, accent.b * scale, 1f);
    }

    /// <summary>
    /// One pip per level along the card's footer: owned levels in the accent colour, the levels this
    /// pick adds (Card.Gain) in white (ChoiceCard blinks them), the rest empty. Returns the white pips.
    /// </summary>
    private Image[] BuildPips(RectTransform face, Card data)
    {
        int gainEnd = Mathf.Min(data.MaxLevel, data.Level + Mathf.Max(1, data.Gain));
        List<Image> next = new List<Image>();
        const int pipSize = 4, gap = 2, y = 47;
        int count = data.MaxLevel;
        int width = count * pipSize + (count - 1) * gap;
        int x0 = Mathf.FloorToInt((CardArt.x - width) / 2f);

        for (int i = 0; i < count; i++)
        {
            bool owned = i < data.Level;
            bool isNext = i >= data.Level && i < gainEnd;
            Sprite sprite = owned || isNext ? style.pipFull : style.pipEmpty;
            Image pip = Layer(face, "Pip", sprite, owned ? data.Accent : Color.white);
            int x = x0 + i * (pipSize + gap);
            PlaceArt(pip.rectTransform, x, y, x + pipSize - 1, y + pipSize - 1);
            if (isNext)
            {
                next.Add(pip);
            }
        }

        return next.ToArray();
    }

    /// <summary>A full-card image layer (or a placed detail, once PlaceArt moves it).</summary>
    public static Image Layer(RectTransform parent, string name, Sprite sprite, Color colour)
    {
        RectTransform rect = NewRect(name, parent);
        Stretch(rect);
        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = colour;
        image.raycastTarget = false;
        return image;
    }

    /// <summary>
    /// Fit a rect to art pixels x0..x1, y0..y1 (inclusive, counted from the card art's top-left),
    /// so UI details sit exactly on the art's pixel grid.
    /// </summary>
    private static void PlaceArt(RectTransform rect, float x0, float y0, float x1, float y1)
    {
        rect.anchorMin = new Vector2(x0 / CardArt.x, 1f - (y1 + 1f) / CardArt.y);
        rect.anchorMax = new Vector2((x1 + 1f) / CardArt.x, 1f - y0 / CardArt.y);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    // ------------------------------------------------------------------ results

    /// <summary>
    /// A panel <paramref name="width"/> wide with content from <paramref name="build"/> (given the body
    /// rect and its inner width, it lays its content out from the top and returns the height used),
    /// and one button under it. Returns once the button is pressed (or Enter, Space, and Esc too when
    /// <paramref name="escapeCloses"/>, or <paramref name="closeKey"/>). The panel stays up: call Hide, or fade out and reload the scene.
    /// </summary>
    public IEnumerator ShowPanel(string title, string subtitle, float width, Func<RectTransform, float, float> build,
                                 string buttonLabel, bool escapeCloses = false, float centreY = 0.42f, KeyCode closeKey = KeyCode.None)
    {
        Open(title, subtitle);
        bool pressed = false;
        const float padX = 48f, padY = 32f;

        RectTransform panel = NewRect("Results", content);
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, centreY);
        panel.pivot = new Vector2(0.5f, 0.5f);
        // Opaque: the project renders in linear colour space, where even 94% alpha lets the turf show through.
        panel.gameObject.AddComponent<Image>().color = new Color(Panel.r, Panel.g, Panel.b, 1f);
        VerticalLayoutGroup column = panel.gameObject.AddComponent<VerticalLayoutGroup>();
        column.padding = new RectOffset((int)padX, (int)padX, (int)padY, (int)padY);
        column.spacing = 14f;
        column.childAlignment = TextAnchor.UpperCenter;
        column.childControlWidth = column.childControlHeight = true;
        column.childForceExpandWidth = true;
        column.childForceExpandHeight = false;
        ContentSizeFitter fitter = panel.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        panel.sizeDelta = new Vector2(width, 0f);
        CanvasGroup panelGroup = panel.gameObject.AddComponent<CanvasGroup>();
        panelGroup.alpha = 0f;

        RectTransform body = NewRect("Body", panel);
        float height = build != null ? build(body, width - padX * 2f) : 0f;
        body.gameObject.AddComponent<LayoutElement>().preferredHeight = height;

        RectTransform spacer = NewRect("Spacer", panel);
        spacer.gameObject.AddComponent<LayoutElement>().preferredHeight = 8f;

        RectTransform buttonRect = NewRect("Button", panel);
        LayoutElement ble = buttonRect.gameObject.AddComponent<LayoutElement>();
        ble.preferredHeight = 80f;
        Image buttonImage = buttonRect.gameObject.AddComponent<Image>();
        buttonImage.color = ButtonColour;
        Button button = buttonRect.gameObject.AddComponent<Button>();
        button.targetGraphic = buttonImage;
        ColorBlock colours = button.colors;
        colours.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
        colours.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        colours.colorMultiplier = 1.2f;
        button.colors = colours;
        button.onClick.AddListener(() => pressed = true);
        TextMeshProUGUI buttonText = Text(buttonRect, 46f, Color.white, TextAlignmentOptions.Center, false);
        buttonText.text = buttonLabel;

        // A tall panel (the results after more than 18 holes) would cover the heading: lift the heading clear of it.
        LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
        float screenHeight = content.rect.height;
        float headingBottom = string.IsNullOrEmpty(subtitle) ? TitleBottom : SubtitleBottom;
        float panelTop = centreY + (panel.rect.height * 0.5f + 12f) / screenHeight;
        float lift = Mathf.Clamp(panelTop - headingBottom, 0f, 0.99f - TitleTop);
        Place(titleText.rectTransform, 0f, TitleBottom + lift, 1f, TitleTop + lift);
        Place(subtitleLabel.rectTransform, 0f, SubtitleBottom + lift, 1f, TitleBottom + lift);

        for (float t = 0f; t < 0.3f; t += Time.unscaledDeltaTime)
        {
            float k = t / 0.3f;
            float back = 1f + 2.2f * Mathf.Pow(k - 1f, 3f) + 1.2f * Mathf.Pow(k - 1f, 2f);
            panel.localScale = Vector3.one * Mathf.Lerp(0.85f, 1f, back);
            panelGroup.alpha = Mathf.Clamp01(k * 2f);
            yield return null;
        }

        panel.localScale = Vector3.one;
        panelGroup.alpha = 1f;

        while (!pressed)
        {
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space) ||
                (escapeCloses && Input.GetKeyDown(KeyCode.Escape)) || Input.GetKeyDown(closeKey))
            {
                pressed = true;
            }

            yield return null;
        }

        // Left open on purpose: the caller either hides it or fades out and reloads the scene.
    }

    /// <summary>Fade out a panel left open by ShowPanel, and unpause.</summary>
    public IEnumerator Hide()
    {
        if (content != null)
        {
            yield return Close();
        }
    }

    // ------------------------------------------------------------------ open / close

    private void Open(string title, string subtitle)
    {
        if (content != null)
        {
            Destroy(content.gameObject);
        }

        IsOpen = true;
        Time.timeScale = 0f;

        content = NewRect("Content", transform);
        Stretch(content);
        contentGroup = content.gameObject.AddComponent<CanvasGroup>();

        Image dim = content.gameObject.AddComponent<Image>();
        dim.color = Dim; // also swallows clicks so nothing behind the screen reacts

        titleText = Text(content, 96f, Color.white, TextAlignmentOptions.Center, false);
        Place(titleText.rectTransform, 0f, TitleBottom, 1f, TitleTop);
        titleText.text = title;

        subtitleLabel = Text(content, 44f, Gold, TextAlignmentOptions.Center, false);
        Place(subtitleLabel.rectTransform, 0f, SubtitleBottom, 1f, TitleBottom);
        subtitleLabel.text = subtitle;

        StartCoroutine(FadeIn(contentGroup));
    }

    private static IEnumerator FadeIn(CanvasGroup group)
    {
        group.alpha = 0f;
        for (float t = 0f; t < 0.2f && group != null; t += Time.unscaledDeltaTime)
        {
            group.alpha = t / 0.2f;
            yield return null;
        }

        if (group != null)
        {
            group.alpha = 1f;
        }
    }

    private IEnumerator Close()
    {
        for (float t = 0f; t < 0.18f; t += Time.unscaledDeltaTime)
        {
            contentGroup.alpha = 1f - t / 0.18f;
            yield return null;
        }

        Destroy(content.gameObject);
        content = null;
        IsOpen = false;
        Time.timeScale = GameFeel.NormalScale;
    }

    // ------------------------------------------------------------------ building helpers

    /// <summary>A text filling <paramref name="parent"/>, in the screen's font (shared with RunSummary).</summary>
    public TextMeshProUGUI Text(Transform parent, float size, Color colour, TextAlignmentOptions alignment, bool wrap) =>
        NewText(parent, font, size, colour, alignment, wrap);
}
