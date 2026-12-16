using System;
using System.IO;
using System.Linq;
using Qingjian;

public static class TodoOverviewTests
{
    static int checks;
    static void Check(bool value, string text) { if (!value) throw new Exception("Todo overview: " + text); checks++; Console.WriteLine("PASS: " + text); }
    public static int Run(string root)
    {
        checks = 0; DateTime now = new DateTime(2026, 10, 2, 12, 30, 0);
        Store store = new Store(Path.Combine(root, "todo-overview")); store.Load(); store.Data.Notes.Clear();
        Note a = store.Add("todo"), b = store.Add("todo"); a.Title = "研究计划"; b.Title = "生活安排";
        Todo today = new Todo { Text = "整理记录", DueDate = now.Date }, earlier = new Todo { Text = "核对结果", DueDate = now.Date.AddDays(-3) }, recent = new Todo { Text = "昨天到期", DueDate = now.Date.AddDays(-1) };
        Todo tomorrow = new Todo { Text = "准备报告", DueDate = now.Date.AddDays(1) }, last = new Todo { Text = "第七天", DueDate = now.Date.AddDays(7) }, later = new Todo { Text = "第八天", DueDate = now.Date.AddDays(8) };
        Todo done = new Todo { Text = "已完成", DueDate = now.Date.AddDays(-2) }, old = new Todo { Text = "旧完成事项", Done = true }, noDate = new Todo { Text = "无截止日期", ReminderAt = now.AddDays(1) };
        done.SetDone(true, now.AddHours(-1)); a.Todos.AddRange(new[] { today, recent, earlier, later, last, tomorrow, done, old, noDate });
        Todo other = new Todo { Text = "买书", DueDate = now.Date }, secondDone = new Todo { Text = "购物归档" }; secondDone.SetDone(true, now.AddDays(-2)); b.Todos.AddRange(new[] { other, secondDone });
        var all = TodoOverview.Search(store.Data, "");
        Check(TodoOverview.Select(all, "today", now).Select(e => e.Item).SequenceEqual(new[] { other, today }), "Today gathers unfinished tasks from different checklists and preserves source order for equal dates");
        Check(TodoOverview.Select(all, "overdue", now).Select(e => e.Item).SequenceEqual(new[] { earlier, recent }), "Overdue orders oldest deadlines first and excludes completed past-due items");
        Check(TodoOverview.Select(all, "upcoming", now).Select(e => e.Item).SequenceEqual(new[] { tomorrow, last }), "Next seven days includes tomorrow through day seven, excluding today and day eight");
        Check(TodoOverview.Select(all, "done", now).Select(e => e.Item).SequenceEqual(new[] { done, secondDone, old }), "Completed tasks sort by known completion time descending with legacy unknown times last");
        Check(!new[] { "today", "overdue", "upcoming" }.Any(g => TodoOverview.Select(all, g, now).Any(e => e.Item == noDate)), "A reminder alone does not put an undated task into a deadline category");
        Check(a.Todos.SequenceEqual(new[] { today, recent, earlier, later, last, tomorrow, done, old, noDate }), "Overview ordering never changes the source checklist order");
        Check(TodoOverview.Search(store.Data, "  研究计划 ").Count == 9, "Searching a checklist title includes its tasks and trims surrounding spaces");
        Check(TodoOverview.Search(store.Data, "核对").Single().Item == earlier && TodoOverview.Search(store.Data, "核对").Count == 1, "Searching task text does not include unrelated sibling tasks");
        other.Text = "Read ABC"; Check(TodoOverview.Search(store.Data, "abc").Single().Item == other, "Overview search handles case-insensitive Latin text");
        b.Title = ""; Check(TodoOverview.Search(store.Data, "无标题便签").Count == 2, "Search includes the displayed fallback title of an untitled checklist");
        Note deleted = store.Add("todo"); deleted.Deleted = true; deleted.Todos.Add(new Todo { Text = "回收站", DueDate = now.Date });
        Note textNote = store.Add("note"); textNote.Todos.Add(new Todo { Text = "非清单", DueDate = now.Date });
        Checklist.Remove(a, tomorrow);
        Check(!TodoOverview.Search(store.Data, "").Any(e => e.Note == deleted || e.Note == textNote || e.Item == tomorrow), "Overview excludes recycled notes, deleted items and non-checklist notes"); Checklist.UndoRemove(a);
        Check(TodoOverview.Select(TodoOverview.Search(store.Data, ""), "today", now.Date.AddDays(1)).Single().Item == tomorrow && TodoOverview.Select(TodoOverview.Search(store.Data, ""), "overdue", now.Date.AddDays(1)).Any(e => e.Item == today), "Crossing midnight moves deadlines to the new correct categories");
        Note year = store.Add("todo"); Todo jan = new Todo { DueDate = new DateTime(2027, 1, 1) }; year.Todos.Add(jan);
        Check(TodoOverview.Matches(new TodoEntry(year, jan), "upcoming", new DateTime(2026, 12, 31)), "Seven-day filtering crosses the year boundary");
        jan.DueDate = DateTime.MaxValue.Date; Check(TodoOverview.Matches(new TodoEntry(year, jan), "today", DateTime.MaxValue), "Filtering the final supported date does not overflow");
        Check(!TodoOverview.Matches(new TodoEntry(year, jan), "unknown", now), "Unknown categories cannot accidentally expose all tasks");
        TodoEntry entry = new TodoEntry(a, today); today.ReminderAt = now.AddHours(1); today.Repeat = "daily";
        Check(TodoOverview.SetDone(store.Data, entry, true, now) && today.CompletedAt == now && today.ReminderAt == null && today.DueDate == now.Date, "Overview completion stamps the original task and retains normal reminder cancellation semantics");
        Check(!TodoOverview.SetDone(store.Data, entry, true, now.AddHours(1)) && today.CompletedAt == now, "Duplicate overview completion is harmless and preserves the original timestamp");
        Check(TodoOverview.SetDone(store.Data, entry, false, now) && today.CompletedAt == null && today.DueDate == now.Date, "Reopening a completed overview item clears only its completion record");
        today.ReminderAt = now.AddHours(3); Check(TodoOverview.SetDate(store.Data, entry, now.AddDays(2)) && today.DueDate == now.Date.AddDays(2) && today.ReminderAt == now.AddHours(3), "Overview date edits preserve the item's independent reminder");
        Check(TodoOverview.SetDate(store.Data, entry, null) && today.DueDate == null, "Clearing a deadline removes the original item's date");
        a.Deleted = true; Check(!TodoOverview.SetDone(store.Data, entry, true, now) && !TodoOverview.SetDate(store.Data, entry, now), "Stale overview actions cannot modify a recycled note"); a.Deleted = false;
        Checklist.Remove(a, today); Check(!TodoOverview.SetDone(store.Data, entry, true, now) && !TodoOverview.SetDate(store.Data, entry, now), "Stale actions cannot modify an item removed from its checklist"); Checklist.UndoRemove(a);
        store.Data.Notes.Remove(a); Check(!TodoOverview.CanEdit(store.Data, entry) && !TodoOverview.SetDate(store.Data, entry, now), "Stale references to replaced or absent notes are rejected"); store.Data.Notes.Add(a);
        TodoOverview.SetDate(store.Data, entry, now); TodoOverview.SetDone(store.Data, entry, true, now); store.Touch(null, a); store.Save();
        Store reload = new Store(store.DirectoryPath); reload.Load(); TodoEntry reloaded = TodoOverview.Search(reload.Data, "整理记录").Single();
        Check(reloaded.Item.CompletedAt == now && reloaded.Item.DueDate == now.Date && TodoOverview.Select(new[] { reloaded }, "done", now).Count == 1, "Overview edits persist through save and reload without a duplicate task");
        CheckCompleteOverview(root, now);
        return checks;
    }
    static void CheckCompleteOverview(string root, DateTime now)
    {
        Store store = new Store(Path.Combine(root, "complete-overview")); store.Load();
        Note a = new Note { Kind = "todo", Title = "项目清单" }, b = new Note { Kind = "todo", Title = "另一清单" };
        Todo undated = new Todo { Text = "同名事项", ReminderAt = now.AddHours(2), Repeat = "daily" }, another = new Todo { Text = "同名事项" };
        Todo past = new Todo { Text = "逾期", DueDate = now.Date.AddDays(-1) }, today = new Todo { Text = "今天", DueDate = now.Date }, far = new Todo { Text = "长期计划", DueDate = now.Date.AddDays(60) }, last = new Todo { Text = "日历末尾", DueDate = DateTime.MaxValue.Date };
        Todo done = new Todo { Text = "已完成无日期", Done = true };
        a.Todos.AddRange(new[] { undated, last, today, done }); b.Todos.AddRange(new[] { another, far, past });
        store.Data.Notes.AddRange(new[] { a, b });
        var all = TodoOverview.Search(store.Data, "");
        Check(TodoOverview.Select(all, "all", now).Select(e => e.Item).SequenceEqual(new[] { past, today, far, last, undated, another }), "All unfinished includes distant dates, orders dated tasks first even at MaxValue, and keeps undated source order");
        Check(TodoOverview.Select(all, "undated", now).Select(e => e.Item).SequenceEqual(new[] { undated, another }), "Undated includes reminder-only tasks and excludes dated or completed tasks");
        Check(TodoOverview.Select(all, "all", now).Select(e => e.Item).Distinct().Count() == 6 && a.Todos.SequenceEqual(new[] { undated, last, today, done }) && b.Todos.SequenceEqual(new[] { another, far, past }), "Complete overview neither duplicates original objects nor reorders source checklists");
        Check(TodoOverview.Select(TodoOverview.Search(store.Data, "同名"), "undated", now).Count == 2 && TodoOverview.Select(TodoOverview.Search(store.Data, "项目清单"), "all", now).Count == 3, "New groups search across notes without merging identical task text");
        Check(!TodoOverview.Matches(new TodoEntry(a, undated), "unknown", now), "Unknown groups also reject undated tasks");
        TodoEntry entry = new TodoEntry(a, undated); string id = undated.Id;
        Check(TodoOverview.SetDate(store.Data, entry, now.AddDays(8)) && !TodoOverview.Matches(entry, "undated", now) && TodoOverview.Matches(entry, "all", now) && !TodoOverview.Matches(entry, "upcoming", now), "Scheduling an undated task beyond seven days keeps it in all unfinished only");
        Check(undated.ReminderAt == now.AddHours(2) && undated.Repeat == "daily" && undated.Id == id && a.Todos[0] == undated, "Scheduling from the new group retains identity, source position and recurring reminder");
        Check(TodoOverview.SetDate(store.Data, entry, null) && TodoOverview.Matches(entry, "undated", now) && TodoOverview.Select(TodoOverview.Search(store.Data, ""), "all", now).Last().Item == another, "Clearing a date restores undated membership and stable ordering");
        Check(TodoOverview.SetDone(store.Data, entry, true, now) && !TodoOverview.Matches(entry, "all", now) && !TodoOverview.Matches(entry, "undated", now) && undated.CompletedAt == now && undated.ReminderAt == null, "Completing an undated task removes it from both new groups and cancels its reminder");
        Check(TodoOverview.SetDone(store.Data, entry, false, now) && TodoOverview.Matches(entry, "undated", now) && undated.CompletedAt == null && undated.ReminderAt == null, "Reopening an undated task returns to both unfinished groups without reviving its reminder");
        a.Deleted = true;
        Check(TodoOverview.Select(TodoOverview.Search(store.Data, ""), "all", now).Count == 3 && TodoOverview.Select(TodoOverview.Search(store.Data, ""), "undated", now).Single().Item == another, "Both new groups exclude every task in a recycled note"); a.Deleted = false;
        Checklist.Remove(b, another);
        Check(TodoOverview.Select(TodoOverview.Search(store.Data, ""), "undated", now).Single().Item == undated, "Removed undated tasks cannot leak from deletion history into the overview"); Checklist.UndoRemove(b);
        store.Touch(null, a); store.Save(); Store loaded = new Store(store.DirectoryPath); loaded.Load();
        Check(TodoOverview.Select(TodoOverview.Search(loaded.Data, ""), "all", now).Select(e => e.Item.Id).SequenceEqual(new[] { past.Id, today.Id, far.Id, last.Id, undated.Id, another.Id }), "New categories reconstruct correctly after reload using only the existing stored fields");
        string legacy = Path.Combine(root, "overview-legacy.json");
        File.WriteAllText(legacy, "{\"Version\":1,\"Notes\":[{\"Id\":\"old\",\"Kind\":\"todo\",\"Repeat\":\"none\",\"Todos\":[{\"Id\":\"old-task\",\"Text\":\"旧待办\"}]}]}");
        var oldEntries = TodoOverview.Search(Store.Read(legacy), "");
        Check(TodoOverview.Select(oldEntries, "all", now).Count == 1 && TodoOverview.Select(oldEntries, "undated", now).Count == 1, "Legacy tasks with no date fields appear in both new groups without inventing a deadline");
    }
}
