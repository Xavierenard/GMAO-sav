using System.Globalization;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using PdfSharp.Fonts;

namespace Comete.Gmao.Api.Features.Devis;

/// <summary>
/// PDF du devis : logo, mention « SAV_Travaux », adresse société, lignes, totaux HT / TVA / TTC.
/// Pas de numéro de mobile (consigne). Bibliothèque PDFsharp / MigraDoc : licence MIT, gratuite pour un usage commercial.
/// Police Liberation Sans (licence SIL OFL, libre) livrée avec l'application, pour fonctionner à l'identique sous Windows et Linux.
/// </summary>
public static class DevisPdf
{
    private static readonly CultureInfo Fr = new("fr-FR");
    private static string Eur(decimal v) => v.ToString("N2", Fr) + " €";
    private static readonly Color Bleu = Color.FromRgb(0, 85, 160);
    private static readonly Color BleuDoux = Color.FromRgb(230, 238, 246);
    private static readonly Color Bordure = Color.FromRgb(184, 205, 227);
    private const string Police = "Liberation Sans";

    private static readonly object Verrou = new();
    private static bool _init;

    private static void Initialiser()
    {
        lock (Verrou)
        {
            if (_init) return;
            GlobalFontSettings.FontResolver = new PoliceLivree();
            _init = true;
        }
    }

    public static byte[] Generer(DevisDetail d)
    {
        Initialiser();
        var doc = new Document();
        doc.Info.Title = $"Devis {d.Numero}";
        doc.Info.Author = "COMETE-J.PARIS";
        var normal = doc.Styles[StyleNames.Normal]!;
        normal.Font.Name = Police;
        normal.Font.Size = 9.5;

        var s = doc.AddSection();
        s.PageSetup.PageFormat = PageFormat.A4;
        s.PageSetup.LeftMargin = s.PageSetup.RightMargin = Unit.FromMillimeter(13);
        s.PageSetup.TopMargin = Unit.FromMillimeter(12);
        s.PageSetup.BottomMargin = Unit.FromMillimeter(18);

        // --- En-tête : société à gauche, devis à droite ---
        var logo = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Assets", "logo.png"));
        var ent = s.AddTable();
        ent.AddColumn(Unit.FromCentimeter(9.5));
        ent.AddColumn(Unit.FromCentimeter(8.5));
        var r = ent.AddRow();
        var img = r.Cells[0].AddImage("base64:" + Convert.ToBase64String(logo));
        img.Width = Unit.FromCentimeter(5);
        img.LockAspectRatio = true;
        Texte(r.Cells[0], "SAV_Travaux", true, 10, Bleu);
        Texte(r.Cells[0], "COMETE-J.PARIS – Fayat Group", true);
        Texte(r.Cells[0], "Z.I du Mont Revois – BP9 – 38280 Anthon");
        Texte(r.Cells[0], "Tél. +33 (0)4 72 46 90 00");

        Texte(r.Cells[1], $"DEVIS {d.Numero}", true, 16, Bleu, ParagraphAlignment.Right);
        Texte(r.Cells[1], $"Date : {d.DateDevis:dd/MM/yyyy}", align: ParagraphAlignment.Right);
        Texte(r.Cells[1], $"Valable {d.ValiditeJours} jours", align: ParagraphAlignment.Right);
        if (d.TicketNumero is not null) Texte(r.Cells[1], $"Ticket : {d.TicketNumero}", align: ParagraphAlignment.Right);

        s.AddParagraph().Format.SpaceAfter = Unit.FromMillimeter(4);

        // --- Bloc client ---
        var cl = s.AddTable();
        cl.AddColumn(Unit.FromCentimeter(18));
        var rc = cl.AddRow();
        rc.Shading.Color = BleuDoux;
        rc.Cells[0].Format.LeftIndent = Unit.FromMillimeter(2);
        Texte(rc.Cells[0], d.Client, true);
        if (!string.IsNullOrWhiteSpace(d.AdresseClient))
            foreach (var l in d.AdresseClient.Split('\n')) Texte(rc.Cells[0], l);
        if (d.Site is not null) Texte(rc.Cells[0], $"Site : {d.Site}");

        s.AddParagraph().Format.SpaceAfter = Unit.FromMillimeter(4);

        // --- Lignes ---
        var t = s.AddTable();
        t.Borders.Color = Bordure;
        t.Borders.Bottom.Width = 0.5;
        t.Format.SpaceBefore = t.Format.SpaceAfter = Unit.FromPoint(2);
        double[] largeurs = [7.2, 2.2, 2.4, 1.6, 1.4, 2.4]; // cm, total 17,2
        foreach (var w in largeurs) t.AddColumn(Unit.FromCentimeter(w));

        var h = t.AddRow();
        h.HeadingFormat = true;
        h.Shading.Color = Bleu;
        string[] titres = ["Désignation", "Qté", "PU HT", "Remise", "TVA", "Total HT"];
        for (var i = 0; i < titres.Length; i++)
        {
            var p = h.Cells[i].AddParagraph(titres[i]);
            p.Format.Font.Bold = true;
            p.Format.Font.Color = Colors.White;
            if (i > 0) p.Format.Alignment = ParagraphAlignment.Right;
        }
        foreach (var l in d.Lignes)
        {
            var row = t.AddRow();
            row.KeepWith = 0;
            string[] v =
            [
                l.Designation, $"{l.Quantite:0.###} {l.Unite}", Eur(l.PrixUnitaireHt),
                l.RemisePct > 0 ? $"{l.RemisePct:0.##} %" : "", $"{l.TauxTva:0.##} %", Eur(l.MontantHt)
            ];
            for (var i = 0; i < v.Length; i++)
            {
                var p = row.Cells[i].AddParagraph(v[i]);
                if (i > 0) p.Format.Alignment = ParagraphAlignment.Right;
            }
        }

        // --- Totaux ---
        s.AddParagraph().Format.SpaceAfter = Unit.FromMillimeter(2);
        var tot = s.AddTable();
        tot.Format.Alignment = ParagraphAlignment.Right;
        tot.Rows.LeftIndent = Unit.FromCentimeter(9);
        tot.AddColumn(Unit.FromCentimeter(5.8));
        tot.AddColumn(Unit.FromCentimeter(3.2));
        void Ligne(string a, string b, bool fort = false)
        {
            var x = tot.AddRow();
            var pa = x.Cells[0].AddParagraph(a);
            var pb = x.Cells[1].AddParagraph(b);
            pb.Format.Alignment = ParagraphAlignment.Right;
            pa.Format.Font.Bold = pb.Format.Font.Bold = fort;
            if (fort) { x.Borders.Top.Width = 1; x.Borders.Top.Color = Bleu; }
        }
        Ligne("Total HT", Eur(d.TotalHt));
        foreach (var g in d.Lignes.GroupBy(l => l.TauxTva).OrderBy(g => g.Key))
            Ligne($"TVA {g.Key:0.##} % sur {Eur(g.Sum(l => l.MontantHt))}", Eur(g.Sum(l => Math.Round(l.MontantHt * l.TauxTva / 100, 2))));
        Ligne("Total TTC", Eur(d.TotalTtc), true);

        if (!string.IsNullOrWhiteSpace(d.Conditions))
        {
            s.AddParagraph().Format.SpaceAfter = Unit.FromMillimeter(4);
            var c = s.AddParagraph("Conditions");
            c.Format.Font.Bold = true;
            s.AddParagraph(d.Conditions);
        }

        // --- Bon pour accord ---
        s.AddParagraph().Format.SpaceAfter = Unit.FromMillimeter(8);
        var ac = s.AddTable();
        ac.Borders.Width = 0.5;
        ac.Borders.Color = Bordure;
        ac.Rows.LeftIndent = Unit.FromCentimeter(9);
        ac.AddColumn(Unit.FromCentimeter(8.2));
        var ra = ac.AddRow();
        ra.Height = Unit.FromCentimeter(3);
        ra.KeepWith = 0;
        ra.Cells[0].Format.LeftIndent = Unit.FromMillimeter(2);
        Texte(ra.Cells[0], "Bon pour accord", true);
        Texte(ra.Cells[0], "Date, nom, cachet et signature :");

        // --- Pied de page ---
        var f = s.Footers.Primary.AddParagraph();
        f.Format.Alignment = ParagraphAlignment.Center;
        f.Format.Font.Size = 8;
        f.AddText($"COMETE-J.PARIS – Devis {d.Numero} – page ");
        f.AddPageField();
        f.AddText(" / ");
        f.AddNumPagesField();

        var rendu = new PdfDocumentRenderer { Document = doc };
        rendu.RenderDocument();
        using var ms = new MemoryStream();
        rendu.PdfDocument.Save(ms, false);
        return ms.ToArray();
    }

    private static void Texte(Cell c, string txt, bool gras = false, double taille = 0, Color? couleur = null,
        ParagraphAlignment align = ParagraphAlignment.Left)
    {
        var p = c.AddParagraph(txt);
        p.Format.Alignment = align;
        p.Format.Font.Bold = gras;
        if (taille > 0) p.Format.Font.Size = taille;
        if (couleur is Color col) p.Format.Font.Color = col;
    }

    /// <summary>Fournit Liberation Sans (Assets/fonts) à PDFsharp, sans dépendre des polices du serveur.</summary>
    private sealed class PoliceLivree : IFontResolver
    {
        public FontResolverInfo? ResolveTypeface(string familyName, bool isBold, bool isItalic)
            => new(isBold ? "LiberationSans-Bold" : "LiberationSans-Regular");

        public byte[]? GetFont(string faceName)
            => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Assets", "fonts", faceName + ".ttf"));
    }
}
