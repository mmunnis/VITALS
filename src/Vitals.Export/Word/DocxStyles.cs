using System.Globalization;

namespace Vitals.Export.Word;

/// <summary>
/// The parts of a Word export that don't depend on the record (sub-project 3 spec 3b): its styles, list numbering,
/// settings and font table, written as WordprocessingML. The approved sample's mapping names the styles: Title, Heading 1
/// to 3 (so the navigation pane and a table of contents work), VITALS Fields, VITALS Table and VITALS Plate. Word names
/// the theme's fonts and falls back to Arial Narrow, Arial and Consolas (spec 3 §7a). Only the theme's checked values
/// (<see cref="ExportTheme.SafeAccent"/> and the fonts VITALS ships) are written into this markup.
/// </summary>
internal static class DocxStyles
{
    public const string Ink = "111B27";
    public const string Steel = "5A6675";
    public const string Hair = "C9CFD6";
    public const string HairStrong = "A9B2BC";
    public const string Edge = "3B4756";
    public const string Panel = "F7F8F9";
    public const string Amber = "F2A900";
    public const string AmberSoft = "FCF1D2";
    public const string Red = "C62D1F";
    public const string Link = "1D4E89";
    public const string CodeBackground = "EEF1F4";

    /// <summary>The fallback Word uses for each family VITALS ships when it isn't installed.</summary>
    public static string Fallback(string family) => family switch
    {
        ExportFonts.BarlowCondensed => "Arial Narrow",
        ExportFonts.MartianMono => "Consolas",
        _ => "Arial",
    };

    public static string Styles(ExportTheme theme, int width)
    {
        var head = theme.SafeHeadingFont;
        var body = theme.SafeBodyFont;
        const string mono = ExportFonts.MartianMono;
        var accent = theme.SafeAccent.TrimStart('#');
        return $$"""
            <w:styles xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">
              <w:docDefaults>
                <w:rPrDefault><w:rPr><w:rFonts w:ascii="{{body}}" w:hAnsi="{{body}}" w:eastAsia="{{body}}" w:cs="{{body}}"/><w:color w:val="{{Ink}}"/><w:sz w:val="21"/><w:szCs w:val="21"/><w:lang w:val="en-US"/></w:rPr></w:rPrDefault>
                <w:pPrDefault><w:pPr><w:spacing w:after="120" w:line="288" w:lineRule="auto"/></w:pPr></w:pPrDefault>
              </w:docDefaults>
              <w:style w:type="paragraph" w:default="1" w:styleId="Normal"><w:name w:val="Normal"/><w:qFormat/></w:style>
              <w:style w:type="character" w:default="1" w:styleId="DefaultParagraphFont"><w:name w:val="Default Paragraph Font"/><w:uiPriority w:val="1"/><w:semiHidden/><w:unhideWhenUsed/></w:style>
              <w:style w:type="table" w:default="1" w:styleId="TableNormal"><w:name w:val="Normal Table"/><w:uiPriority w:val="99"/><w:semiHidden/><w:unhideWhenUsed/><w:tblPr><w:tblInd w:w="0" w:type="dxa"/><w:tblCellMar><w:top w:w="0" w:type="dxa"/><w:left w:w="108" w:type="dxa"/><w:bottom w:w="0" w:type="dxa"/><w:right w:w="108" w:type="dxa"/></w:tblCellMar></w:tblPr></w:style>
              <w:style w:type="numbering" w:default="1" w:styleId="NoList"><w:name w:val="No List"/><w:uiPriority w:val="99"/><w:semiHidden/><w:unhideWhenUsed/></w:style>
              <w:style w:type="paragraph" w:styleId="Title"><w:name w:val="Title"/><w:basedOn w:val="Normal"/><w:next w:val="Normal"/><w:uiPriority w:val="10"/><w:qFormat/><w:pPr><w:keepNext/><w:spacing w:after="80" w:line="216" w:lineRule="auto"/></w:pPr><w:rPr><w:rFonts w:ascii="{{head}}" w:hAnsi="{{head}}" w:cs="{{head}}"/><w:b/><w:bCs/><w:sz w:val="69"/><w:szCs w:val="69"/></w:rPr></w:style>
              <w:style w:type="paragraph" w:styleId="Heading1"><w:name w:val="heading 1"/><w:basedOn w:val="Normal"/><w:next w:val="Normal"/><w:uiPriority w:val="9"/><w:qFormat/><w:pPr><w:keepNext/><w:keepLines/><w:pBdr><w:top w:val="single" w:sz="18" w:space="9" w:color="{{Ink}}"/></w:pBdr><w:spacing w:before="360" w:after="240" w:line="240" w:lineRule="auto"/><w:outlineLvl w:val="0"/></w:pPr><w:rPr><w:rFonts w:ascii="{{head}}" w:hAnsi="{{head}}" w:cs="{{head}}"/><w:b/><w:bCs/><w:caps/><w:spacing w:val="6"/><w:sz w:val="33"/><w:szCs w:val="33"/></w:rPr></w:style>
              <w:style w:type="paragraph" w:styleId="Heading2"><w:name w:val="heading 2"/><w:basedOn w:val="Normal"/><w:next w:val="Normal"/><w:uiPriority w:val="9"/><w:unhideWhenUsed/><w:qFormat/><w:pPr><w:keepNext/><w:keepLines/><w:spacing w:before="240" w:after="80" w:line="240" w:lineRule="auto"/><w:outlineLvl w:val="1"/></w:pPr><w:rPr><w:rFonts w:ascii="{{head}}" w:hAnsi="{{head}}" w:cs="{{head}}"/><w:b/><w:bCs/><w:sz w:val="27"/><w:szCs w:val="27"/></w:rPr></w:style>
              <w:style w:type="paragraph" w:styleId="Heading3"><w:name w:val="heading 3"/><w:basedOn w:val="Normal"/><w:next w:val="Normal"/><w:uiPriority w:val="9"/><w:unhideWhenUsed/><w:qFormat/><w:pPr><w:keepNext/><w:keepLines/><w:pBdr><w:bottom w:val="single" w:sz="4" w:space="3" w:color="{{Hair}}"/></w:pBdr><w:spacing w:before="240" w:after="120" w:line="240" w:lineRule="auto"/><w:outlineLvl w:val="2"/></w:pPr><w:rPr><w:rFonts w:ascii="{{head}}" w:hAnsi="{{head}}" w:cs="{{head}}"/><w:b/><w:bCs/><w:caps/><w:color w:val="{{Steel}}"/><w:spacing w:val="12"/><w:sz w:val="20"/><w:szCs w:val="20"/></w:rPr></w:style>
              <w:style w:type="paragraph" w:styleId="Heading4"><w:name w:val="heading 4"/><w:basedOn w:val="Normal"/><w:next w:val="Normal"/><w:uiPriority w:val="9"/><w:unhideWhenUsed/><w:qFormat/><w:pPr><w:keepNext/><w:spacing w:before="160" w:after="60"/><w:outlineLvl w:val="3"/></w:pPr><w:rPr><w:b/><w:bCs/><w:sz w:val="23"/><w:szCs w:val="23"/></w:rPr></w:style>
              <w:style w:type="paragraph" w:styleId="Heading5"><w:name w:val="heading 5"/><w:basedOn w:val="Normal"/><w:next w:val="Normal"/><w:uiPriority w:val="9"/><w:unhideWhenUsed/><w:qFormat/><w:pPr><w:keepNext/><w:spacing w:before="120" w:after="60"/><w:outlineLvl w:val="4"/></w:pPr><w:rPr><w:color w:val="{{Steel}}"/><w:sz w:val="21"/><w:szCs w:val="21"/></w:rPr></w:style>
              <w:style w:type="paragraph" w:customStyle="1" w:styleId="VitalsLabel"><w:name w:val="VITALS Label"/><w:basedOn w:val="Normal"/><w:qFormat/><w:pPr><w:spacing w:after="0" w:line="240" w:lineRule="auto"/></w:pPr><w:rPr><w:rFonts w:ascii="{{head}}" w:hAnsi="{{head}}" w:cs="{{head}}"/><w:caps/><w:color w:val="{{Steel}}"/><w:spacing w:val="6"/><w:sz w:val="18"/><w:szCs w:val="18"/></w:rPr></w:style>
              <w:style w:type="paragraph" w:customStyle="1" w:styleId="VitalsSmall"><w:name w:val="VITALS Small"/><w:basedOn w:val="Normal"/><w:qFormat/><w:pPr><w:spacing w:after="60"/></w:pPr><w:rPr><w:color w:val="{{Steel}}"/><w:sz w:val="19"/><w:szCs w:val="19"/></w:rPr></w:style>
              <w:style w:type="paragraph" w:customStyle="1" w:styleId="VitalsCell"><w:name w:val="VITALS Cell"/><w:basedOn w:val="Normal"/><w:qFormat/><w:pPr><w:spacing w:after="40" w:line="264" w:lineRule="auto"/></w:pPr></w:style>
              <w:style w:type="paragraph" w:customStyle="1" w:styleId="VitalsCode"><w:name w:val="VITALS Code"/><w:basedOn w:val="Normal"/><w:pPr><w:pBdr><w:top w:val="single" w:sz="4" w:space="4" w:color="{{Hair}}"/><w:left w:val="single" w:sz="4" w:space="4" w:color="{{Hair}}"/><w:bottom w:val="single" w:sz="4" w:space="4" w:color="{{Hair}}"/><w:right w:val="single" w:sz="4" w:space="4" w:color="{{Hair}}"/></w:pBdr><w:shd w:val="clear" w:color="auto" w:fill="{{CodeBackground}}"/><w:spacing w:before="60" w:after="120" w:line="240" w:lineRule="auto"/><w:ind w:left="96" w:right="96"/></w:pPr><w:rPr><w:rFonts w:ascii="{{mono}}" w:hAnsi="{{mono}}" w:cs="{{mono}}"/><w:sz w:val="18"/><w:szCs w:val="18"/></w:rPr></w:style>
              <w:style w:type="paragraph" w:customStyle="1" w:styleId="VitalsQuote"><w:name w:val="VITALS Quote"/><w:basedOn w:val="Normal"/><w:pPr><w:pBdr><w:left w:val="single" w:sz="18" w:space="9" w:color="{{HairStrong}}"/></w:pBdr><w:ind w:left="240"/></w:pPr><w:rPr><w:color w:val="{{Steel}}"/></w:rPr></w:style>
              <w:style w:type="paragraph" w:styleId="ListParagraph"><w:name w:val="List Paragraph"/><w:basedOn w:val="Normal"/><w:uiPriority w:val="34"/><w:qFormat/><w:pPr><w:spacing w:after="60"/><w:ind w:left="720"/><w:contextualSpacing/></w:pPr></w:style>
              <w:style w:type="paragraph" w:styleId="Header"><w:name w:val="header"/><w:basedOn w:val="Normal"/><w:uiPriority w:val="99"/><w:unhideWhenUsed/><w:pPr><w:tabs><w:tab w:val="right" w:pos="{{width}}"/></w:tabs><w:spacing w:after="0" w:line="240" w:lineRule="auto"/></w:pPr><w:rPr><w:rFonts w:ascii="{{head}}" w:hAnsi="{{head}}" w:cs="{{head}}"/><w:caps/><w:color w:val="{{Steel}}"/><w:spacing w:val="14"/><w:sz w:val="16"/><w:szCs w:val="16"/></w:rPr></w:style>
              <w:style w:type="paragraph" w:styleId="Footer"><w:name w:val="footer"/><w:basedOn w:val="Normal"/><w:uiPriority w:val="99"/><w:unhideWhenUsed/><w:pPr><w:tabs><w:tab w:val="right" w:pos="{{width}}"/></w:tabs><w:spacing w:after="0" w:line="240" w:lineRule="auto"/></w:pPr><w:rPr><w:color w:val="{{Steel}}"/><w:sz w:val="15"/><w:szCs w:val="15"/></w:rPr></w:style>
              <w:style w:type="paragraph" w:styleId="TOCHeading"><w:name w:val="TOC Heading"/><w:basedOn w:val="VitalsLabel"/><w:next w:val="Normal"/><w:uiPriority w:val="39"/><w:unhideWhenUsed/><w:qFormat/><w:pPr><w:keepNext/><w:pBdr><w:top w:val="single" w:sz="4" w:space="6" w:color="{{Hair}}"/></w:pBdr><w:spacing w:before="240" w:after="60"/></w:pPr></w:style>
              <w:style w:type="paragraph" w:styleId="TOC1"><w:name w:val="toc 1"/><w:basedOn w:val="Normal"/><w:next w:val="Normal"/><w:uiPriority w:val="39"/><w:unhideWhenUsed/><w:pPr><w:tabs><w:tab w:val="right" w:leader="dot" w:pos="{{width}}"/></w:tabs><w:spacing w:after="40"/></w:pPr><w:rPr><w:sz w:val="20"/><w:szCs w:val="20"/></w:rPr></w:style>
              <w:style w:type="paragraph" w:styleId="TOC2"><w:name w:val="toc 2"/><w:basedOn w:val="Normal"/><w:next w:val="Normal"/><w:uiPriority w:val="39"/><w:unhideWhenUsed/><w:pPr><w:tabs><w:tab w:val="right" w:leader="dot" w:pos="{{width}}"/></w:tabs><w:spacing w:after="20"/><w:ind w:left="400"/></w:pPr><w:rPr><w:color w:val="{{Steel}}"/><w:sz w:val="19"/><w:szCs w:val="19"/></w:rPr></w:style>
              <w:style w:type="character" w:styleId="Hyperlink"><w:name w:val="Hyperlink"/><w:basedOn w:val="DefaultParagraphFont"/><w:uiPriority w:val="99"/><w:unhideWhenUsed/><w:rPr><w:color w:val="{{Link}}"/><w:u w:val="single"/></w:rPr></w:style>
              <w:style w:type="character" w:customStyle="1" w:styleId="VitalsMono"><w:name w:val="VITALS Mono"/><w:basedOn w:val="DefaultParagraphFont"/><w:qFormat/><w:rPr><w:rFonts w:ascii="{{mono}}" w:hAnsi="{{mono}}" w:cs="{{mono}}"/><w:sz w:val="18"/><w:szCs w:val="18"/></w:rPr></w:style>
              <w:style w:type="character" w:customStyle="1" w:styleId="VitalsCodeChar"><w:name w:val="VITALS Code Char"/><w:basedOn w:val="VitalsMono"/><w:qFormat/><w:rPr><w:shd w:val="clear" w:color="auto" w:fill="{{CodeBackground}}"/></w:rPr></w:style>
              <w:style w:type="character" w:customStyle="1" w:styleId="VitalsNumber"><w:name w:val="VITALS Number"/><w:basedOn w:val="DefaultParagraphFont"/><w:rPr><w:rFonts w:ascii="{{mono}}" w:hAnsi="{{mono}}" w:cs="{{mono}}"/><w:b w:val="0"/><w:caps w:val="0"/><w:color w:val="FFFFFF"/><w:spacing w:val="0"/><w:sz w:val="17"/><w:szCs w:val="17"/><w:shd w:val="clear" w:color="auto" w:fill="{{accent}}"/></w:rPr></w:style>
              <w:style w:type="table" w:customStyle="1" w:styleId="VitalsFields"><w:name w:val="VITALS Fields"/><w:basedOn w:val="TableNormal"/><w:uiPriority w:val="59"/><w:pPr><w:spacing w:after="40" w:line="264" w:lineRule="auto"/></w:pPr><w:tblPr><w:tblBorders><w:top w:val="single" w:sz="4" w:space="0" w:color="{{Hair}}"/><w:bottom w:val="single" w:sz="4" w:space="0" w:color="{{Hair}}"/><w:insideH w:val="single" w:sz="4" w:space="0" w:color="{{Hair}}"/></w:tblBorders><w:tblCellMar><w:top w:w="100" w:type="dxa"/><w:left w:w="0" w:type="dxa"/><w:bottom w:w="60" w:type="dxa"/><w:right w:w="160" w:type="dxa"/></w:tblCellMar></w:tblPr></w:style>
              <w:style w:type="table" w:customStyle="1" w:styleId="VitalsTable"><w:name w:val="VITALS Table"/><w:basedOn w:val="TableNormal"/><w:uiPriority w:val="59"/><w:pPr><w:spacing w:after="20" w:line="252" w:lineRule="auto"/></w:pPr><w:rPr><w:sz w:val="19"/><w:szCs w:val="19"/></w:rPr><w:tblPr><w:tblBorders><w:bottom w:val="single" w:sz="4" w:space="0" w:color="{{Hair}}"/><w:insideH w:val="single" w:sz="4" w:space="0" w:color="{{Hair}}"/></w:tblBorders><w:tblCellMar><w:top w:w="100" w:type="dxa"/><w:left w:w="0" w:type="dxa"/><w:bottom w:w="60" w:type="dxa"/><w:right w:w="120" w:type="dxa"/></w:tblCellMar></w:tblPr></w:style>
              <w:style w:type="table" w:customStyle="1" w:styleId="VitalsPlate"><w:name w:val="VITALS Plate"/><w:basedOn w:val="TableNormal"/><w:uiPriority w:val="59"/><w:pPr><w:spacing w:after="0" w:line="252" w:lineRule="auto"/></w:pPr><w:tblPr><w:tblBorders><w:top w:val="single" w:sz="12" w:space="0" w:color="{{Edge}}"/><w:left w:val="single" w:sz="12" w:space="0" w:color="{{Edge}}"/><w:bottom w:val="single" w:sz="12" w:space="0" w:color="{{Edge}}"/><w:right w:val="single" w:sz="12" w:space="0" w:color="{{Edge}}"/><w:insideH w:val="single" w:sz="4" w:space="0" w:color="{{Hair}}"/><w:insideV w:val="single" w:sz="4" w:space="0" w:color="{{Hair}}"/></w:tblBorders><w:tblCellMar><w:top w:w="120" w:type="dxa"/><w:left w:w="200" w:type="dxa"/><w:bottom w:w="120" w:type="dxa"/><w:right w:w="200" w:type="dxa"/></w:tblCellMar></w:tblPr></w:style>
            </w:styles>
            """;
    }

    /// <summary>Bullets and numbers, nine levels each; each list of the document is a numbering of its own, so it starts at 1.</summary>
    public static string Numbering(IReadOnlyList<bool> ordered)
    {
        static string Levels(bool ordered) => string.Concat(Enumerable.Range(0, 9).Select(level =>
        {
            var indent = (level + 1) * 360;
            var text = ordered ? $"%{level + 1}." : level % 2 == 0 ? "•" : "◦";
            var format = ordered ? (level % 3) switch { 0 => "decimal", 1 => "lowerLetter", _ => "lowerRoman" } : "bullet";
            return string.Create(CultureInfo.InvariantCulture, $"""<w:lvl w:ilvl="{level}"><w:start w:val="1"/><w:numFmt w:val="{format}"/><w:lvlText w:val="{text}"/><w:lvlJc w:val="left"/><w:pPr><w:ind w:left="{indent}" w:hanging="360"/></w:pPr></w:lvl>""");
        }));

        var instances = string.Concat(ordered.Select((isOrdered, i) =>
            string.Create(CultureInfo.InvariantCulture, $"""<w:num w:numId="{i + 1}"><w:abstractNumId w:val="{(isOrdered ? 1 : 0)}"/><w:lvlOverride w:ilvl="0"><w:startOverride w:val="1"/></w:lvlOverride></w:num>""")));
        return $"""
            <w:numbering xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">
              <w:abstractNum w:abstractNumId="0"><w:multiLevelType w:val="hybridMultilevel"/>{Levels(ordered: false)}</w:abstractNum>
              <w:abstractNum w:abstractNumId="1"><w:multiLevelType w:val="hybridMultilevel"/>{Levels(ordered: true)}</w:abstractNum>
              {instances}
            </w:numbering>
            """;
    }

    /// <summary>
    /// Word updates the table of contents' page numbers when the file is opened (the sample's mapping), so the file asks
    /// it to update its fields; it opens in Word's current mode, not compatibility mode.
    /// </summary>
    public const string Settings = """
        <w:settings xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">
          <w:defaultTabStop w:val="720"/>
          <w:characterSpacingControl w:val="doNotCompress"/>
          <w:updateFields w:val="true"/>
          <w:compat><w:compatSetting w:name="compatibilityMode" w:uri="http://schemas.microsoft.com/office/word" w:val="15"/></w:compat>
        </w:settings>
        """;

    /// <summary>The fonts the file names, each with the fallback Word should use when it isn't installed.</summary>
    public static string Fonts(ExportTheme theme)
    {
        var families = new[] { theme.SafeHeadingFont, theme.SafeBodyFont, ExportFonts.MartianMono }.Distinct();
        var fonts = string.Concat(families.Select(family =>
        {
            var (kind, pitch) = family == ExportFonts.MartianMono ? ("modern", "fixed") : ("swiss", "variable");
            return $"""<w:font w:name="{family}"><w:altName w:val="{Fallback(family)}"/><w:charset w:val="00"/><w:family w:val="{kind}"/><w:pitch w:val="{pitch}"/></w:font>""";
        }));
        return $"""<w:fonts xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">{fonts}</w:fonts>""";
    }
}
