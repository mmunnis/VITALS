using System.Text;
using MigraDoc.DocumentObjectModel;

namespace Vitals.Export.Pdf;

/// <summary>Text into MigraDoc runs, for every PDF the exports make (a record's export and its on-call summary).</summary>
internal static class PdfRuns
{
    /// <summary>
    /// Text into a run, each character in a face that can draw it: the run's own face (<paramref name="font"/> when the
    /// run names none), else Martian Mono (which also has Cyrillic, arrows and check marks), else "?" (PDFsharp would draw
    /// a box the width of nothing, over the next letter). Break points (zero-width spaces) are kept: PDFsharp breaks lines
    /// there and draws nothing.
    /// </summary>
    public static void Fill(FormattedText run, string text, string font)
    {
        var face = PdfFonts.FaceOf(string.IsNullOrEmpty(run.Font.Name) ? font : run.Font.Name, run.Font.Bold);
        var mono = PdfFonts.FaceOf(ExportFonts.MartianMono, run.Font.Bold);
        var plain = new StringBuilder();
        var fallback = new StringBuilder();
        void Flush()
        {
            if (plain.Length > 0)
            {
                run.AddText(plain.ToString());
                plain.Clear();
            }

            if (fallback.Length > 0)
            {
                run.AddFormattedText(fallback.ToString()).Font.Name = ExportFonts.MartianMono;
                fallback.Clear();
            }
        }

        for (var i = 0; i < text.Length; i++)
        {
            var point = char.ConvertToUtf32(text, i);
            var character = char.ConvertFromUtf32(point);
            i += character.Length - 1;
            if (point is 0x200B or ' ' || PdfFonts.Covers(face, point))
            {
                if (fallback.Length > 0)
                {
                    Flush();
                }

                plain.Append(character);
            }
            else
            {
                if (plain.Length > 0)
                {
                    Flush();
                }

                if (PdfFonts.Covers(mono, point))
                {
                    fallback.Append(character);
                }
                else
                {
                    plain.Append('?');
                }
            }
        }

        Flush();
    }
}
