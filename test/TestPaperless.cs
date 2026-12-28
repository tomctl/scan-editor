// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Upload against a fake Paperless: fields, lists, errors, keys and menus
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Controls;

partial class T
{
    async Task UploadTest(string o)
    {
        try
        {
            for (int i = 0; i < 160 && !File.Exists(o + @"\tk.txt"); i++)
                await Task.Delay(500);
            string tk = File.ReadAllText(o + @"\tk.txt").Trim();
            TargetFolder = o + @"\target1";
            await Open(o + @"\all.pdf", ImportKind.Both);
            Split(Docs[0].Pages[2]);
            Split(Docs[1].Pages[2]);
            Text.Enqueue(null);
            await Send();
            Ok("canceled without a token", Service.Lists == null && !Service.HasToken);
            Text.Enqueue("falsch");
            Text.Enqueue(tk);
            await Send();
            Ok(
                "wrong token rejected, right one accepted",
                Last.Contains("ungültig") && Service.Lists != null && Service.HasToken,
                Last
            );
            Ok("token stored unreadably", !Encoding.ASCII.GetString(File.ReadAllBytes(Service.FilePath)).Contains(tk));
            Service.Lists = null;
            Service.Merge(null);
            Ok("remembered token works", Service.Lists["tags"].ContainsKey("wohnung"));
            var a = Docs[0];
            a.Name = "2021-07-06 Erika Muster 2020 Nebenkostenabrechnung ä€";
            a.Date = FileNames.DateFrom(a.Name);
            Ok("date from the name", a.Date == "06.07.2021", a.Date);
            a.Correspondent = "Erika Muster";
            a.Type = "abrechnung";
            a.Tags.Add("Wohnung");
            a.Tags.Add("Neu & schön");
            foreach (var d in Docs.Skip(1))
            {
                d.Correspondent = a.Correspondent;
                d.Type = a.Type;
                d.Tags = a.Tags.ToList();
            }
            Docs[1].Name = "Zweites: a/b.pdf";
            Docs[1].Title = "Eigener Titel";
            Docs[2].Date = "31.2.2020";
            Func<string> different = () => (string)((MenuItem)DocMenu(this, Docs[1]).Items[0]).Header;
            bool main = SavingIsMain;
            SavingIsMain = true;
            Draw();
            Ok("normally saves: the menu offers sending", different() == "An Paperless senden", different());
            SavingIsMain = false;
            Draw();
            Photo(this, o + @"\g1.png");
            // Menu on the document: only save this one, although it normally sends
            await Until(() => !images.Pending(workspace.Pages) && !texts.Pending(workspace.Pages));
            var arrows = Buttons(this)
                .Where(x => x.IsVisible && ((x.ToolTip as string) ?? "").StartsWith("Mehr für dieses"))
                .ToArray();
            Ok("menu on every document", arrows.Length == Docs.Count, arrows.Length);
            Ok("normally sends: the menu offers saving", different() == "Als PDF speichern", different());
            var menu = DocMenu(this, Docs[1]);
            menu.IsOpen = true;
            await Task.Delay(300);
            MenuPhoto(menu, o + @"\g6.png");
            menu.IsOpen = false;
            var closed = Stopwatch.StartNew();
            Ok("menu closed: drawing continues", await Until(() => !menuOpen, 5), menuOpen);
            Console.WriteLine("  Menu closed after " + closed.ElapsedMilliseconds + " ms");
            int pdfs = Directory.GetFiles(TargetFolder, "*.pdf").Length;
            await FileSingle(new[] { Docs[1] }, false, true);
            Ok(
                "saved instead of sent",
                Directory.GetFiles(TargetFolder, "*.pdf").Length == pdfs + 1 && Outbox.All().Length == 0 && Docs.Count == 2,
                Last
            );
            Undo();
            SavingIsMain = main;
            Draw();
            await Send();
            Ok("wrong date reported", Last.Contains("TT.MM.JJJJ"), Last);
            Docs[2].Date = "";
            Answer.Enqueue(false);
            await Send();
            Ok(
                "new entries only after asking",
                Last.Contains("Erika Muster")
                    && Last.Contains("Neu & schön")
                    && !Last.Contains("brechnung")
                    && !Docs.Any(d => d.IsSent),
                Last
            );
            var docs = Docs.ToList();
            Answer.Enqueue(true);
            Last = "";
            await Send();
            Ok(
                "all in the outbox, window empty",
                docs.All(d => d.IsSent)
                    && Last.StartsWith("In Paperless neu anlegen?")
                    && !Unsaved
                    && Docs.Count == 0
                    && TitleText.StartsWith("✓ 3 Dokumente im Postausgang"),
                Last + TitleText + " Menü offen: " + menuOpen + ", Zeichnen fällig: " + DrawDue
            );
            Func<Task> sent = async () => await Until(() => Outbox.All().All(x => !x.Offen), 60);
            await sent();
            Ok(
                "all arrived in Paperless",
                Outbox.All().Length == 3 && Outbox.All().All(x => x.Stand == OutboxItem.Finished && x.Nummer != ""),
                string.Join(" / ", Outbox.All().Select(x => x.Stand + " " + x.Meldung))
            );
            await Until(() => Service.Lists["correspondents"].ContainsKey("Erika Muster"));
            Ok("newly created ones are known in the editor", Service.Lists["tags"].ContainsKey("Neu & schön"));
            Photo(this, o + @"\g4.png");
            Undo();
            Photo(this, o + @"\g2.png");
            await Send();
            Ok("do not send twice", Last.Contains("schon an Paperless"), Last);
            Omit(Docs[0].Pages[1]);
            Ok("changed = open again", !Docs[0].IsSent && Unsaved);
            Undo();
            Ok("undone = sent", Docs[0].IsSent && Docs[0].Name.StartsWith("2021"));
            Docs[1].Sent = null;
            Service.Url = "http://localhost:18999";
            await Send();
            await Until(() => Outbox.Problem != null);
            Ok("not reachable: waits in the outbox", Outbox.Problem.Contains("nicht erreichbar"), Outbox.Problem);
            Service.Url = "http://localhost:18086";
            await sent();
            var alreadyThere = Outbox.All().Where(x => x.Stand == OutboxItem.NeedsDecision).ToArray();
            Ok(
                "the same file again: asks",
                alreadyThere.Length == 1 && alreadyThere[0].Meldung.StartsWith("Genau diese Datei"),
                string.Join(" / ", Outbox.All().Select(x => x.Stand + " " + x.Meldung))
            );
            Answer.Enqueue(true);
            RemoveFromOutbox(alreadyThere);
            Undo();
            Ok("removed = open again", !docs[1].IsSent);
            string z2 = o + @"\target";
            string oldRow = TargetFolder;
            string message = Umlauts(o + @"\fehlt", Service.Url, "", "", true, false);
            Ok("missing folder rejected", message != null && TargetFolder == oldRow, message);
            message = Umlauts(oldRow, "ht tp:/meldung", "", "", true, false);
            Ok("wrong address rejected", message != null && Service.Url.EndsWith("18086"), message);
            message = Umlauts("\"" + z2 + "\"", "http://localhost:18086/api/", "", "", true, false);
            Ok(
                "folder and address applied",
                message == null && TargetFolder == z2 && Service.Url == "http://localhost:18086" && Service.Lists != null,
                message + TargetFolder + Service.Url
            );
            TargetFolder = "";
            Service.Url = "";
            ReadConfig();
            Ok(
                "still there after a restart",
                TargetFolder == z2 && Service.Url == "http://localhost:18086",
                TargetFolder + Service.Url
            );
            Ok("allowed without Paperless", Umlauts(z2, "", "", "", true, false) == null && Service.Url == "" && !Service.Ready);
            Umlauts(z2, "paperless.example:8081", "", "", true, false);
            Ok(
                "https added, connect again",
                Service.Url == "https://paperless.example:8081" && Service.Lists == null && Service.HasToken,
                Service.Url
            );
            OpenSettings(SectionPaperless);
            Photo(Preview, o + @"\g3.png");
            Preview.Close();
            Text.Enqueue(tk);
            Service.Url = "http://localhost:18086";
            await Settings();
            Ok("connected through the settings", Service.Lists != null);
            await Save();
            Undo();
            docs = Docs.ToList();
            docs[1].Sent = null;
            Omit(docs[1].Pages[1]);
            Copy = Properties.On = true;
            await Send();
            await sent();
            Ok(
                "copy when sending",
                docs[1].IsSent && PropertiesIn(z2 + @"\Zweites- a-b (2).pdf") != null && !Docs.Contains(docs[1]),
                Last
            );
            var pt = await Task.Run(() =>
                PaperlessCheck("http://localhost:1", "x")
                + PaperlessCheck("http://localhost:18086/", "")
                + PaperlessCheck("http://localhost:18086", "falsch")
            );
            Ok(
                "connection checked",
                pt.StartsWith("✗ Adresse: Paperless ist nicht")
                    && pt.Contains("✓ Verbunden: 1 Korrespondent")
                    && pt.EndsWith("✗ Token: Der Paperless-Token ist ungültig.")
                    && Service.HasToken,
                pt
            );
            Copy = Properties.On = false;
            var on = Current();
            on.Dpi = 2;
            on.Color = 1;
            on.Straight = false;
            on.SetUpright = false;
            on.SavingIsMain = true;
            on.Printer = "localhost:5";
            Ok("everything applied", Apply(on) == null && DpiIndex == 2 && SavingIsMain && !SetUpright);
            SetUpright = true;
            DpiIndex = ColorIndex = 0;
            Straight = true;
            SavingIsMain = false;
            Choice = "";
            ReadConfig();
            Ok("settings remembered", DpiIndex == 2 && ColorIndex == 1 && !Straight && SavingIsMain && Choice == "localhost:5");
            Choice = "";
            Draw();
            Photo(this, o + @"\g5.png");
            Ok("saving to the new folder", Directory.GetFiles(z2, "2021-07-06*.pdf").Length == 1);
            Docs.Clear();
            await Open(o + @"\b1.jpg".Replace("b1.jpg", "letters.pdf"), ImportKind.Finished);
            await WaitFor(() => Docs[0].Pages.All(s => s.Content != null));
            Service.Url = "http://localhost:18086";
            Service.Merge(null);
            Docs[0].Forget();
            Docs[0].Name = "2021-07-06 Erika Muster 2020 Nebenkostenabrechnung ä€";
            Docs[0].Date = "06.07.2021";
            Docs[0].DateByHand = true;
            Docs[0].Correspondent = "Erika Muster";
            Last = "";
            await Send();
            await sent();
            alreadyThere = Outbox.All().Where(x => x.Stand == OutboxItem.NeedsDecision).ToArray();
            Ok(
                "scanned again, already in Paperless: asks",
                alreadyThere.Length == 1 && alreadyThere[0].Meldung.StartsWith("Gleicher Titel, Datum und Korrespondent"),
                string.Join(" / ", Outbox.All().Select(x => x.Titel + " " + x.Stand + " " + x.Meldung))
            );
            Answer.Enqueue(true);
            RemoveFromOutbox(alreadyThere);
            Ok(
                "other date, other sender: no warning",
                Service.Similar("2020 Nebenkostenabrechnung ä€", "2021-07-07", "Erika Muster").Length == 0
                    && Service.Similar("2020 Nebenkostenabrechnung ä€", "2021-07-06", "").Length == 0
            );
            string p = o + @"\b1.jpg";
            string m = "";
            try
            {
                for (int i = 0; i < 2; i++)
                {
                    string au = Service.Upload(o + @"\letters.pdf", "doppelt.pdf", "doppelt", "", "", "", new string[0]);
                    bool known;
                    for (int k = 0; k < 40 && Service.Check(au, out known) == null; k++)
                        await Task.Delay(1000);
                }
            }
            catch (InvalidOperationException e)
            {
                m = e.Message;
            }
            Ok("duplicate is reported", m.Contains("gibt es dort schon als Dokument Nr."), m);
        }
        catch (Exception e)
        {
            failures++;
            Console.WriteLine("ABORTED " + e);
        }
        Console.WriteLine(failures == 0 ? "ALL OK" : failures + " FAILED");
        Unsaved = false;
        Close();
    }
}
