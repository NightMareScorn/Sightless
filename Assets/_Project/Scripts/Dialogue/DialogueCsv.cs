using System;
using System.Collections.Generic;
using System.Text;

namespace Sightless.Dialogue
{
    /// <summary>One CSV record and the file line it starts on (1 = the header).</summary>
    public readonly struct DialogueCsvRow
    {
        /// <summary>The line the record starts on, counted from 1.</summary>
        public readonly int Line;
        /// <summary>The cells, unquoted.</summary>
        public readonly string[] Cells;

        /// <summary>Creates a row.</summary>
        public DialogueCsvRow(int line, string[] cells)
        {
            Line = line;
            Cells = cells;
        }
    }

    /// <summary>
    /// Reads the dialogue table (DEV-06 spec A): RFC 4180 CSV (quoted cells, commas and doubled quotes inside quotes,
    /// line breaks inside quotes, LF or CRLF, an optional UTF-8 BOM), then turns rows into <see cref="DialogueLine"/>s.
    /// Pure: the importer and the tests share it. Errors carry the file line so the table can be fixed.
    /// </summary>
    public static class DialogueCsv
    {
        /// <summary>Columns every table must have.</summary>
        public static readonly string[] RequiredColumns = { "id", "speaker", "mode", "text", "lock" };

        /// <summary>Separator between CHOICE labels in the <c>choices</c> column.</summary>
        public const char CHOICE_SEPARATOR = '|';

        /// <summary>Splits <paramref name="csv"/> into records. Blank lines are skipped. An unclosed quote is an error.</summary>
        public static List<DialogueCsvRow> ReadRows(string csv, List<string> errors)
        {
            var rows = new List<DialogueCsvRow>();
            if (string.IsNullOrEmpty(csv)) return rows;
            int i = csv[0] == '﻿' ? 1 : 0;
            int line = 1;
            var cells = new List<string>();
            var cell = new StringBuilder();
            int recordLine = line;
            bool inQuotes = false;
            bool any = false;

            for (; i < csv.Length; i++)
            {
                char c = csv[i];
                if (inQuotes)
                {
                    if (c == '"')
                    {
                        if (i + 1 < csv.Length && csv[i + 1] == '"')
                        {
                            cell.Append('"');
                            i++;
                        }
                        else inQuotes = false;
                    }
                    else
                    {
                        if (c == '\n') line++;
                        if (c != '\r' || i + 1 >= csv.Length || csv[i + 1] != '\n') cell.Append(c);
                    }
                    continue;
                }
                switch (c)
                {
                    case '"':
                        inQuotes = true;
                        any = true;
                        break;
                    case ',':
                        cells.Add(cell.ToString());
                        cell.Clear();
                        any = true;
                        break;
                    case '\r':
                        break;
                    case '\n':
                        EndRecord();
                        line++;
                        recordLine = line;
                        break;
                    default:
                        cell.Append(c);
                        any = true;
                        break;
                }
            }
            if (inQuotes) errors?.Add($"line {recordLine}: a quoted cell is never closed.");
            EndRecord();
            return rows;

            void EndRecord()
            {
                if (any || cell.Length > 0)
                {
                    cells.Add(cell.ToString());
                    rows.Add(new DialogueCsvRow(recordLine, cells.ToArray()));
                }
                cells.Clear();
                cell.Clear();
                any = false;
            }
        }

        /// <summary>
        /// Reads the whole table into lines. Returns the lines that parsed; every problem (missing column, empty or
        /// duplicate id, unknown speaker / mode, lock not yes / no, a hint that does not parse, CHOICE labels that are not
        /// exactly two, labels on a line that is not CHOICE) is added to <paramref name="errors"/> with its line.
        /// </summary>
        public static List<DialogueLine> ParseLines(string csv, List<string> errors)
        {
            errors = errors ?? new List<string>();
            var lines = new List<DialogueLine>();
            List<DialogueCsvRow> rows = ReadRows(csv, errors);
            if (rows.Count == 0)
            {
                errors.Add("the table is empty.");
                return lines;
            }

            var column = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            string[] header = rows[0].Cells;
            for (int c = 0; c < header.Length; c++) column[header[c].Trim()] = c;
            foreach (string required in RequiredColumns)
            {
                if (column.ContainsKey(required)) continue;
                errors.Add($"line {rows[0].Line}: column '{required}' is missing.");
                return lines;
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int r = 1; r < rows.Count; r++)
            {
                DialogueCsvRow row = rows[r];
                string Cell(string name) =>
                    column.TryGetValue(name, out int c) && c < row.Cells.Length ? row.Cells[c] : string.Empty;

                string id = Cell("id").Trim();
                int before = errors.Count;
                if (id.Length == 0) errors.Add($"line {row.Line}: empty id.");
                else if (!seen.Add(id)) errors.Add($"line {row.Line}: id '{id}' is used twice.");

                if (!TryParseSpeaker(Cell("speaker"), out DialogueSpeakerId speaker))
                    errors.Add($"line {row.Line} ({id}): unknown speaker '{Cell("speaker")}'.");
                if (!TryParseMode(Cell("mode"), out DialogueMode mode))
                    errors.Add($"line {row.Line} ({id}): unknown mode '{Cell("mode")}'.");
                string lockCell = Cell("lock").Trim().ToLowerInvariant();
                if (lockCell != "yes" && lockCell != "no")
                    errors.Add($"line {row.Line} ({id}): lock must be yes or no, not '{Cell("lock")}'.");
                if (!DialogueHint.TryParse(Cell("hint"), out DialogueHint hint))
                    errors.Add($"line {row.Line} ({id}): hint '{Cell("hint")}' is not Action:conditionN.");
                if (Cell("text").Length == 0) errors.Add($"line {row.Line} ({id}): empty text.");

                string[] labels = SplitChoices(Cell("choices"));
                if (labels.Length > 0 && mode != DialogueMode.Choice)
                    errors.Add($"line {row.Line} ({id}): choices on a line that is not CHOICE.");
                else if (labels.Length != 0 && labels.Length != 2)
                    errors.Add($"line {row.Line} ({id}): a CHOICE needs two labels, not {labels.Length}.");

                if (errors.Count == before)
                    lines.Add(new DialogueLine(id, speaker, mode, Cell("text"), lockCell == "yes", hint, labels));
            }
            return lines;
        }

        /// <summary>Splits a <c>choices</c> cell on '|' (each label trimmed); empty → none.</summary>
        public static string[] SplitChoices(string cell)
        {
            if (string.IsNullOrWhiteSpace(cell)) return Array.Empty<string>();
            string[] parts = cell.Split(CHOICE_SEPARATOR);
            for (int i = 0; i < parts.Length; i++) parts[i] = parts[i].Trim();
            return parts;
        }

        /// <summary>ELDER / MASTER / SYSTEM / DISCIPLE, any case.</summary>
        public static bool TryParseSpeaker(string cell, out DialogueSpeakerId speaker) =>
            TryParseName(cell, out speaker);

        /// <summary>TALK / TEACH / CALL / CHOICE, any case.</summary>
        public static bool TryParseMode(string cell, out DialogueMode mode) => TryParseName(cell, out mode);

        private static bool TryParseName<T>(string cell, out T value) where T : struct, Enum
        {
            value = default;
            string s = (cell ?? string.Empty).Trim();
            if (s.Length == 0 || char.IsDigit(s[0]) || s[0] == '-') return false;
            return Enum.TryParse(s, true, out value) && Enum.IsDefined(typeof(T), value);
        }
    }
}
