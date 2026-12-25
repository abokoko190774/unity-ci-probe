// The six players. Provisional: the names are a straw man main is putting in
// front of the owner, so every one of them is a string here and nothing else -
// changing a name must never mean touching a scene, a model or a layout.
//
// Identity is carried three ways, cheapest first: a name over the head on the
// pitch, an accent colour on the shared model (collar, belt, boots), and a card
// with a portrait when the portraits land. The kit colour still says which team
// a player is on; the accent says which player. That order matters - an accent
// loud enough to compete with the kit would make a team unreadable at a glance,
// which is the fault the accent exists to fix in the first place.
//
// No real footballers, no real kits, no crests, no sponsor marks: invented
// nicknames and invented faces only.
public static class Roster
{
    public class Entry
    {
        public readonly string Name;      // what is over his head
        public readonly string Archetype; // what he is, in one word
        public readonly string Move;      // his signature move, for the card
        public readonly string Note;      // one line of what it means in play
        public readonly string Accent;    // his colour zone on the model

        public Entry(string name, string archetype, string move, string note, string accent)
        {
            Name = name; Archetype = archetype; Move = move; Note = note; Accent = accent;
        }
    }

    public static readonly Entry[] All =
    {
        new Entry("صاروخ", "سريع", "الانطلاقة",
                  "بيسبق آخر مدافع، وضعيف في الالتحام", "#e8b23c"),
        new Entry("حيطة", "سند", "التثبيت",
                  "بيحتفظ بالكورة، وبطيء في اللف", "#c9622a"),
        new Entry("نحلة", "مراوغ", "الرقصة",
                  "تحكم قريب، وبتتزق بسهولة", "#8a8f3c"),
        new Entry("مطرقة", "مدمر", "الدفعة",
                  "بيستعيد الكورة، وبيعمل أخطاء", "#8e2f2a"),
        new Entry("ثعلب", "مخادع", "الخدعة",
                  "المهارة ليه، وأضعف تسديدة", "#7d3560"),
        new Entry("صخرة", "صندوق", "الصدمة",
                  "قوي وبطيء، والأفضل في الهوا", "#9a6b34"),
    };

    public static int Count { get { return All.Length; } }

    // Home takes the first three, away the last three, so all six names are on
    // the pitch at once and no player is a duplicate of another.
    public static int IndexFor(bool ai, int slot)
    {
        int i = (ai ? 3 : 0) + slot;
        return i % All.Length;
    }

    public static Entry For(int index)
    {
        if (All.Length == 0) return null;
        return All[((index % All.Length) + All.Length) % All.Length];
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
