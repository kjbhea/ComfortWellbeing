using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Security;
using System.Text;

namespace ComfortWellbeing.Desktop.Services;

/// <summary>
/// 외부 라이브러리 없이 ReportTable 을 .xlsx (Office Open XML) 한 시트로 저장한다.
/// 제목(굵게) → 조회조건 → 빈 줄 → 머리글(굵게·배경) → 데이터 → 합계(굵게). 숫자는 #,##0 서식의 숫자 셀.
/// </summary>
public static class XlsxWriter
{
    // styles.xml 의 cellXfs 순서
    private const int StyleText = 0, StyleTitle = 1, StyleHeader = 2, StyleNumber = 3, StyleTotalText = 4, StyleTotalNumber = 5, StyleCell = 6;

    public static void Save(ReportTable table, string path, string sheetName)
    {
        if (File.Exists(path)) File.Delete(path);
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);

        Add(zip, "[Content_Types].xml", """
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
              <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
              <Default Extension="xml" ContentType="application/xml"/>
              <Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>
              <Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>
              <Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"/>
            </Types>
            """);
        Add(zip, "_rels/.rels", """
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
              <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/>
            </Relationships>
            """);
        Add(zip, "xl/_rels/workbook.xml.rels", """
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
              <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/>
              <Relationship Id="rId2" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/>
            </Relationships>
            """);
        Add(zip, "xl/workbook.xml", $"""
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">
              <sheets><sheet name="{Esc(sheetName)}" sheetId="1" r:id="rId1"/></sheets>
            </workbook>
            """);
        Add(zip, "xl/styles.xml", """
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <styleSheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
              <numFmts count="1"><numFmt numFmtId="164" formatCode="#,##0"/></numFmts>
              <fonts count="3">
                <font><sz val="10"/><name val="맑은 고딕"/></font>
                <font><b/><sz val="14"/><name val="맑은 고딕"/></font>
                <font><b/><sz val="10"/><name val="맑은 고딕"/></font>
              </fonts>
              <fills count="4">
                <fill><patternFill patternType="none"/></fill>
                <fill><patternFill patternType="gray125"/></fill>
                <fill><patternFill patternType="solid"><fgColor rgb="FFE9F0FB"/></patternFill></fill>
                <fill><patternFill patternType="solid"><fgColor rgb="FFF5F7FA"/></patternFill></fill>
              </fills>
              <borders count="2">
                <border><left/><right/><top/><bottom/><diagonal/></border>
                <border><left style="thin"><color rgb="FFBFC7D3"/></left><right style="thin"><color rgb="FFBFC7D3"/></right><top style="thin"><color rgb="FFBFC7D3"/></top><bottom style="thin"><color rgb="FFBFC7D3"/></bottom><diagonal/></border>
              </borders>
              <cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs>
              <cellXfs count="7">
                <xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0"/>
                <xf numFmtId="0" fontId="1" fillId="0" borderId="0" xfId="0" applyFont="1"/>
                <xf numFmtId="0" fontId="2" fillId="2" borderId="1" xfId="0" applyFont="1" applyFill="1" applyBorder="1" applyAlignment="1"><alignment horizontal="center"/></xf>
                <xf numFmtId="164" fontId="0" fillId="0" borderId="1" xfId="0" applyNumberFormat="1" applyBorder="1"/>
                <xf numFmtId="0" fontId="2" fillId="3" borderId="1" xfId="0" applyFont="1" applyFill="1" applyBorder="1" applyAlignment="1"><alignment horizontal="center"/></xf>
                <xf numFmtId="164" fontId="2" fillId="3" borderId="1" xfId="0" applyNumberFormat="1" applyFont="1" applyFill="1" applyBorder="1"/>
                <xf numFmtId="0" fontId="0" fillId="0" borderId="1" xfId="0" applyBorder="1"/>
              </cellXfs>
            </styleSheet>
            """);

        var sb = new StringBuilder();
        sb.Append("""<?xml version="1.0" encoding="UTF-8" standalone="yes"?>""");
        sb.Append("""<worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">""");
        sb.Append("<cols>");
        for (var c = 0; c < table.Columns.Count; c++)
        {
            var width = Math.Max(8, table.Columns[c].Width / 7.0);
            sb.Append(CultureInfo.InvariantCulture, $"""<col min="{c + 1}" max="{c + 1}" width="{width:0.#}" customWidth="1"/>""");
        }
        sb.Append("</cols><sheetData>");

        var row = 0;
        void Row(Action body) { row++; sb.Append(CultureInfo.InvariantCulture, $"""<row r="{row}">"""); body(); sb.Append("</row>"); }

        Row(() => Text(sb, row, 0, table.Title, StyleTitle));
        foreach (var condition in table.Conditions) Row(() => Text(sb, row, 0, condition, StyleText));
        row++; // 빈 줄

        Row(() => { for (var c = 0; c < table.Columns.Count; c++) Text(sb, row, c, table.Columns[c].Header, StyleHeader); });

        foreach (var item in table.Rows)
        {
            Row(() =>
            {
                for (var c = 0; c < table.Columns.Count; c++)
                {
                    var col = table.Columns[c];
                    var value = col.Value(item);
                    if (col.IsNumber && value is long or int) Number(sb, row, c, Convert.ToInt64(value), StyleNumber);
                    else Text(sb, row, c, ReportTable.Format(value, col.IsNumber), StyleCell);
                }
            });
        }

        var totals = table.Totals();
        Row(() =>
        {
            for (var c = 0; c < table.Columns.Count; c++)
            {
                if (totals[c] is long sum) Number(sb, row, c, sum, StyleTotalNumber);
                else Text(sb, row, c, totals[c] as string ?? string.Empty, StyleTotalText);
            }
        });

        sb.Append("</sheetData></worksheet>");
        Add(zip, "xl/worksheets/sheet1.xml", sb.ToString());
    }

    private static void Text(StringBuilder sb, int row, int col, string text, int style)
        => sb.Append(CultureInfo.InvariantCulture, $"""<c r="{Ref(row, col)}" t="inlineStr" s="{style}"><is><t xml:space="preserve">{Esc(text)}</t></is></c>""");

    private static void Number(StringBuilder sb, int row, int col, long value, int style)
        => sb.Append(CultureInfo.InvariantCulture, $"""<c r="{Ref(row, col)}" s="{style}"><v>{value}</v></c>""");

    private static string Ref(int row, int col)
    {
        var name = string.Empty;
        for (var n = col + 1; n > 0; n = (n - 1) / 26) name = (char)('A' + (n - 1) % 26) + name;
        return name + row.ToString(CultureInfo.InvariantCulture);
    }

    private static string Esc(string s) => SecurityElement.Escape(s) ?? string.Empty;

    private static void Add(ZipArchive zip, string name, string content)
    {
        var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
        using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
        writer.Write(content.Trim());
    }
}
