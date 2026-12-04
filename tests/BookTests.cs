using System;
using System.IO;

static partial class Tests {
    static void BookTests() {
        string dir = Path.Combine(root, "book1");
        Settings s = Settings.Load(dir);
        Ok(!s.Mute && !s.Quiet && s.Notices && s.Services == 0, "default settings");
        s.Mute = true; s.Quiet = true; s.Notices = false; s.Services = 12; s.Save();
        Settings t = Settings.Load(dir); Ok(t.Mute && t.Quiet && !t.Notices && t.Services == 12, "settings round trip");
        File.WriteAllText(Path.Combine(dir, "settings.txt"), "garbage\r\nservices=-4\r\nmute=banana\r\n=\r\n");
        t = Settings.Load(dir); Ok(!t.Mute && t.Services == 0 && t.Notices, "garbage settings tolerated");

        Book b = Book.Load(dir); Ok(b.Records.Count == 0, "empty book");
        Record r = new Record(); r.When = clock; r.Kind = "State funeral"; r.Names.Add("budget_v2.xlsx"); r.Names.Add("line\r\nbreak.txt"); r.Closing = "Ashes to ashes, bytes to bytes.";
        b.Add(r);
        string kept = b.Sign(r, "rev", "Gone too soon.\r\nToo soon. " + new string('z', 300));
        Ok(kept != null && kept.StartsWith("rev: Gone too soon.") && kept.Length == "rev: ".Length + 200 && kept.IndexOf('\n') < 0, "guestbook cleaned and cut to 200");
        Ok(b.Sign(r, "rev", "   \r\n ") == null, "empty signature ignored");
        b.Flowers(r, "rev");
        Book c = Book.Load(dir);
        Ok(c.Records.Count == 1 && c.Records[0].Kind == "State funeral" && c.Records[0].When == clock && c.Records[0].Names.Count == 2 && c.Records[0].Names[1] == "line  break.txt"
            && c.Records[0].Closing == r.Closing && c.Records[0].Flowers == "rev" && c.Records[0].Guests.Count == 1 && c.Records[0].Guests[0] == kept, "book round trip");
        for (int i = 0; i < 510; i++) { Record x = new Record(); x.When = clock.AddMinutes(i); x.Names.Add("f" + i + ".txt"); c.Records.Add(x); }
        Record last = new Record(); last.When = clock.AddDays(1); last.Names.Add("last.txt"); c.Add(last);
        Ok(c.Records.Count == Book.Cap && c.Records[c.Records.Count - 1].Names[0] == "last.txt", "book capped at 500, newest kept");
        Ok(Book.Load(dir).Records.Count == Book.Cap, "cap survives a reload");
        c.Clear(); Ok(!File.Exists(c.FilePath) && Book.Load(dir).Records.Count == 0, "clear deletes the book");
        File.WriteAllText(Path.Combine(dir, "book.txt"), "nonsense\r\n=== not a date | x\r\nname: y\r\n=== 2026-12-04 09:00:00 | Funeral\r\nname: ok.txt\r\n");
        Book g = Book.Load(dir); Ok(g.Records.Count == 1 && g.Records[0].Names[0] == "ok.txt", "damaged book tolerated");
    }
}
