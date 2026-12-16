using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Controls;

namespace Qingjian
{
    public sealed partial class EditorPanel
    {
        sealed class EntryDraft
        {
            internal string Text;
            internal int Start, Length;
        }
        // Drafts belong to this editor session, not to persisted notes or other windows.
        readonly Dictionary<Note, EntryDraft> entryDrafts = new Dictionary<Note, EntryDraft>();
        void RememberEntryDraft()
        {
            foreach (Note stale in entryDrafts.Keys.Where(n => !store.Data.Notes.Contains(n)).ToList()) entryDrafts.Remove(stale);
            if (note == null || note.Kind != "todo" || !store.Data.Notes.Contains(note)) return;
            if (add.Text.Length == 0) entryDrafts.Remove(note);
            else entryDrafts[note] = new EntryDraft { Text = add.Text, Start = add.SelectionStart, Length = add.SelectionLength };
        }
        void RestoreEntryDraft()
        {
            EntryDraft draft;
            if (note == null || note.Kind != "todo" || !entryDrafts.TryGetValue(note, out draft)) draft = new EntryDraft { Text = "" };
            ReplaceBoundText(add, draft.Text, true);
            int start = Math.Min(draft.Start, add.Text.Length);
            add.Select(start, Math.Min(draft.Length, add.Text.Length - start));
            composing.Remove(add);
        }
        static void ReplaceBoundText(TextBox field, string text, bool newOwner = false)
        {
            text = text ?? "";
            if (!newOwner && field.Text == text) return;
            int start = newOwner ? 0 : field.SelectionStart, length = newOwner ? 0 : field.SelectionLength;
            bool undoEnabled = field.IsUndoEnabled;
            field.IsUndoEnabled = false;
            try
            {
                if (field.Text != text) field.Text = text;
                start = Math.Min(start, field.Text.Length);
                field.Select(start, Math.Min(length, field.Text.Length - start));
            }
            finally { field.IsUndoEnabled = undoEnabled; }
        }
    }
}
