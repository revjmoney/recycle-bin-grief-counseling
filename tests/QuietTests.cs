using System;
using System.Windows.Forms;

// The Department of Quiet Hours (Office No. 7).
static partial class Tests {
    static void QuietTests() {
        Rig r = new Rig().Go(); r.Run(31);
        r.S.Quiet = true; int checks = r.S.QuietChecks;
        r.Die(@"C:\Users\rev\Downloads\minutes.docx", 4000); r.Run(3);
        Ok(r.A.Notice == null && r.S.Played.Count == 0, "quiet: no notice, no chime");
        Ok(r.A.Book.Records.Count == 1 && r.A.Book.Records[0].Kind == "Quiet service" && r.A.Book.Records[0].Guests[0] == Eulogy.Ignored, "quiet: a quiet service at once");
        r.Run(60); Ok(r.S.QuietChecks - checks <= 70, "asks about once a second (" + (r.S.QuietChecks - checks) + ")");

        // A state funeral waits; a second one is held quietly.
        r.DieMany(60, @"C:\old\"); r.Run(3);
        Ok(r.A.Funeral == null && r.A.Waiting.Count == 1, "quiet: state funeral waits");
        r.Run(150);
        r.DieMany(70, @"C:\older\"); r.Run(3);
        Ok(r.A.Waiting.Count == 1 && r.A.Book.Records.Count == 2, "quiet: a second state funeral is held quietly (" + r.A.Book.Records.Count + ")");

        // Miracles and interments are not announced, and not saved up.
        r.A.Info(App.Interments, "interred"); r.Run(2); Ok(r.A.Notice == null && r.A.Infos.Count == 0, "quiet: no interment notice");

        // Asking still works: the sample funeral.
        int played = r.S.Played.Count;
        r.A.Sample(false); r.Run(1); Ok(r.A.Funeral != null, "quiet: a sample you ask for still opens");
        r.A.Funeral.Close(); r.Run(1); Ok(r.A.Funeral == null, "sample closed");

        // The demonstration still runs in full.
        r.A.RunDemo(); bool sawInfo = false, sawState = false;
        for (int i = 0; i < 600; i++) { r.Run(0.1); if (r.A.Notice != null && !r.A.Notice.HasButtons) sawInfo = true; if (r.A.Funeral != null && r.A.Funeral.Svc.Sample && r.A.Funeral.Svc.Kind == ServiceKind.State) { sawState = true; r.A.Funeral.Close(); } }
        Ok(sawInfo && sawState, "quiet: the demo you ask for still shows everything (" + sawInfo + "," + sawState + ")");
        r.Run(20); if (r.A.Funeral != null) { r.A.Funeral.Close(); r.Run(1); }
        // Quiet ends: 2 minutes of grace, then the one waiting state funeral, and nothing else.
        r.S.Quiet = false; r.Run(App.QuietGrace - 5);
        Ok(r.A.Funeral == null && r.A.Waiting.Count == 1, "nothing in the first 2 minutes after quiet");
        r.Run(10); Ok(r.A.Funeral != null && r.A.Waiting.Count == 0 && r.A.Notice == null, "then the state funeral opens, alone");
        r.A.Funeral.Close(); r.Run(1);
        r.Die(@"C:\Users\rev\Desktop\after.txt", 10); r.Run(2); Ok(r.A.Notice != null, "after quiet, notices are back");
        r.Close(); r.Gone("quiet");

        // The end of quiet is noticed on time even when nothing is waiting.
        r = new Rig().Go(); r.Run(31); r.S.Quiet = true; r.Run(2);
        r.Die(@"C:\Users\rev\Desktop\night.txt", 10); r.Run(3); Ok(r.A.Notice == null, "quiet death, no notice");
        r.S.Quiet = false; r.Run(3 * 3600);
        r.Die(@"C:\Users\rev\Desktop\morning.txt", 10); r.Run(2); Ok(r.A.Notice != null, "hours after quiet, the next death gets its notice");
        // A notice already up when quiet starts is not kept alive by more deaths.
        r.Run(15); r.Die(@"C:\Users\rev\Desktop\a.txt", 10); r.Run(2); Ok(r.A.Notice != null, "a notice is up");
        r.S.Quiet = true; r.Run(1.5);
        r.Die(@"C:\Users\rev\Desktop\b.txt", 10); r.Run(2);
        Ok(r.A.Notice == null, "quiet: the next death takes the notice down instead of renewing it");
        Ok(r.A.Book.Records[r.A.Book.Records.Count - 1].Kind.StartsWith("Quiet service") && r.A.Book.Records[r.A.Book.Records.Count - 1].Names.Count == 2, "both recorded in one quiet service");
        r.Close(); r.Gone("quiet 2");
    }
}
