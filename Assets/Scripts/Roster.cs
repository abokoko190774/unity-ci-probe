using UnityEngine;

// The six players. Provisional: the names are a straw man main is putting in
// front of the owner, so every one of them is a string here and nothing else -
// changing a name must never mean touching a scene, a model or a layout.
//
// The stats are real now, and this is the only place they live. Each player has
// a multiplier on his side's base top speed, acceleration and shot power, an
// absolute turn rate in degrees per second, and his own skill dash. A multiplier
// rather than an absolute number on purpose: the two sides keep the human/AI
// difference the game already had, and the roster only shapes each side.
//
// The two trios are tuned to the same total with a different shape - your three
// are quicker and turn faster, their three hit harder and turn slower. The
// averages are within a few percent of each other on speed, acceleration and
// shot; turning is the widest gap, which is why it is the first thing to look at
// if one side starts feeling stronger.
//
// No real footballers, no real kits, no crests, no sponsor marks: invented
// nicknames and invented faces only.
public static class Roster
{
    // The approved kit, shirt and shorts per man. Warm against cool: his side is the
    // warm set, the CPU the cool one, and the shorts carry the value so the two sides
    // separate at twenty pixels even when the hues start to crowd.
    // The approved kit, final table. Order is the roster order: صاروخ, حيطة, نحلة,
    // مطرقة, ثعلب, صخرة. Warm against cool, and the shorts carry the value so the two
    // sides separate at twenty pixels: grey #6B7280 on the navy floor, bone #EDE6D6
    // against it, so a man reads as two blocks rather than one smear.
    static readonly string[] HomeShirts = { "#E14A2E", "#E07A2E", "#FFDD66", "#8F2A2E", "#FFB52E", "#5E1220" };
    static readonly string[] HomeShorts = { "#EDE6D6", "#6B7280", "#6B7280", "#6B7280", "#EDE6D6", "#F2EBDD" };
    static readonly string[] AwayShirts = { "#2E8AC2", "#3A9BC4", "#7FDCD2", "#2A5A7E", "#6AC8DE", "#1A2E4A" };
    static readonly string[] AwayShorts = { "#EDE6D6", "#6B7280", "#6B7280", "#6B7280", "#EDE6D6", "#F2EBDD" };

    // The keepers are outside both team sets on purpose: green and purple cannot be
    // mistaken for a shirt on either side, which is the whole job of the last man.
    public const string HomeKeeperShirt = "#00E676";
    public const string HomeKeeperShorts = "#6B7280";
    public const string AwayKeeperShirt = "#A855F7";
    public const string AwayKeeperShorts = "#EDE6D6";

    static Color Parse(string hex, Color fallback)
    {
        Color c;
        return ColorUtility.TryParseHtmlString(hex, out c) ? c : fallback;
    }

    public static Color Shirt(int index, bool away)
    {
        if (index < 0) return Parse(away ? AwayKeeperShirt : HomeKeeperShirt, Color.magenta);
        string[] set = away ? AwayShirts : HomeShirts;
        return index < set.Length ? Parse(set[index], Color.gray) : Color.gray;
    }

    public static Color Shorts(int index, bool away)
    {
        if (index < 0) return Parse(away ? AwayKeeperShorts : HomeKeeperShorts, Color.black);
        string[] set = away ? AwayShorts : HomeShorts;
        return index < set.Length ? Parse(set[index], Color.black) : Color.black;
    }

    public class Entry
    {
        public readonly string Name;      // what is over his head
        public readonly string Archetype; // what he is, in one word
        public readonly string Move;      // his signature move, for the card and the skill plate
        public readonly string Note;      // one line of what it means in play
        public readonly string Accent;    // his colour zone on the model
        public readonly float Speed;      // multiplier on his side's top speed
        public readonly float Accel;      // multiplier on his side's acceleration
        public readonly float Shot;       // multiplier on his side's shot power
        public readonly float Turn;       // degrees per second he can turn
        public readonly float DashTime;   // his skill move, seconds
        public readonly float DashCooldown;
        public readonly float DashSpeed;  // m/s while dashing
        public readonly float Height;     // multiplier on the standard height
        public readonly float Build;      // multiplier on his width and depth

        public Entry(string name, string archetype, string move, string note, string accent,
                     float speed, float accel, float shot, float turn,
                     float dashTime, float dashCooldown, float dashSpeed,
                     float height, float build)
        {
            Name = name; Archetype = archetype; Move = move; Note = note; Accent = accent;
            Speed = speed; Accel = accel; Shot = shot; Turn = turn;
            DashTime = dashTime; DashCooldown = dashCooldown; DashSpeed = dashSpeed;
            Height = height; Build = build;
        }
    }

    // What a player gets when there is no roster entry: exactly the game as it
    // was before the roster, so a missing entry can never make someone broken.
    public static readonly Entry Default = new Entry("", "", "", "", "#ffffff",
        1f, 1f, 1f, 240f, 0.32f, 1.1f, 10.5f, 1f, 1f);

    public static readonly Entry[] All =
    {
        // Your three: quick, nimble, quicker to turn.
        new Entry("صاروخ", "سريع", "الانطلاقة",
                  "بيسبق آخر مدافع، وضعيف في الالتحام", "#e8b23c",
                  1.15f, 1.15f, 1.00f, 300f, 0.30f, 1.20f, 10.5f, 1.00f, 0.92f),
        new Entry("حيطة", "سند", "التثبيت",
                  "بيحتفظ بالكورة، وبطيء في اللف", "#c9622a",
                  0.90f, 0.88f, 1.05f, 170f, 0.28f, 1.30f, 10.0f, 1.07f, 1.14f),
        new Entry("نحلة", "مراوغ", "الرقصة",
                  "تحكم قريب، وبتتزق بسهولة", "#8a8f3c",
                  1.05f, 1.12f, 0.95f, 330f, 0.32f, 1.10f, 10.5f, 0.90f, 0.94f),
        // Their three: heavier, harder shooting, slower to come round.
        new Entry("مطرقة", "مدمر", "الدفعة",
                  "بيستعيد الكورة، وبيعمل أخطاء", "#8e2f2a",
                  1.02f, 0.98f, 1.10f, 240f, 0.28f, 1.25f, 10.0f, 1.03f, 1.10f),
        new Entry("ثعلب", "مخادع", "الخدعة",
                  "المهارة ليه، وأضعف تسديدة", "#7d3560",
                  1.08f, 1.10f, 0.85f, 330f, 0.44f, 0.80f, 11.5f, 0.95f, 0.90f),
        new Entry("صخرة", "صندوق", "الصدمة",
                  "قوي وبطيء، والأفضل في الهوا", "#9a6b34",
                  0.92f, 0.85f, 1.05f, 210f, 0.26f, 1.35f, 9.5f, 1.12f, 1.20f),
    };

    public static int Count { get { return All.Length; } }

    // How tall and how broad this man is, as multipliers. A keeper is not in the roster, so
    // he gets the standard build rather than a missing value.
    // The spread is the point: the shortest man is a fifth shorter than the tallest and the
    // broadest is a third broader than the narrowest, which is the range a real squad has
    // and the range that reads as six different men rather than one man six times. The
    // first pass sat inside seven per cent, which was the same complaint in a smaller font.
    public static void Shape(int index, out float height, out float build)
    {
        if (index < 0 || index >= All.Length) { height = 1f; build = 1f; return; }
        height = All[index].Height;
        build = All[index].Build;
    }

    // Both sides field the same six. 7v7 needs twelve outfielders and we have six
    // names, so mirroring is the only version where nobody is anonymous - and it
    // makes the two teams equal in total strength by construction rather than by
    // tuning. Each name appears once in each kit; the kit says whose he is.
    // The keeper has no roster entry at all: he is a role, not one of the six.
    // A slot that has no roster entry used to come back as -1, and -1 is what the
    // HUD read as "this man is the keeper": on eleven a side slots 8, 9 and 10
    // were silently fielded as three keepers and given the default stats. The
    // keeper is now named by his slot and nothing else, and a slot outside the
    // team is an error in the log rather than a quiet -1.
    public static int IndexFor(bool ai, int slot)
    {
        if (slot < 0 || slot >= GameBootstrap.TeamSize)
        {
            Debug.LogError("ROSTER_SLOT_OUT_OF_RANGE slot=" + slot + " teamSize=" + GameBootstrap.TeamSize +
                           " roster=" + All.Length + " side=" + (ai ? "away" : "home") +
                           " - no such slot; fielding roster entry 0");
            return 0;
        }
        if (slot == GameBootstrap.KeeperSlot) return -1;
        return slot % All.Length;
    }

    public static Entry For(int index)
    {
        if (index < 0 || All.Length == 0) return Default;
        return All[index % All.Length];
    }

    // The accent as it goes on the model, which is not the raw portrait colour:
    // the portraits are painted dark and their colours sit close to both kits at
    // collar size, so each one is lifted a fifth toward white to stay readable
    // against the red and the blue. The hue is the portrait's, the value is the
    // pitch's. The card will use the raw hex, where the portrait sits beside it
    // and there is nothing to fight.
    public static UnityEngine.Color AccentFor(int index)
    {
        Entry e = For(index);
        string hex = e != null ? e.Accent : "#ffffff";
        UnityEngine.Color c;
        if (!UnityEngine.ColorUtility.TryParseHtmlString(hex, out c)) c = UnityEngine.Color.white;
        return UnityEngine.Color.Lerp(c, UnityEngine.Color.white, 0.20f);
    }
}
