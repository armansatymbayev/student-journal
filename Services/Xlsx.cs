using System.IO.Compression;
using System.Security;
using System.Text;
using System.Xml.Linq;

namespace StudentJournal.Services;

/// <summary>Чтение и запись простых файлов .xlsx (первый лист, текстовые значения) без сторонних библиотек.</summary>
public static class Xlsx
{
    private static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    public const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    public static List<string[]> Read(Stream file)
    {
        using var zip = new ZipArchive(file, ZipArchiveMode.Read);

        var shared = new List<string>();
        if (zip.GetEntry("xl/sharedStrings.xml") is { } strings)
        {
            using var s = strings.Open();
            shared = XDocument.Load(s).Root!.Elements(Main + "si")
                .Select(si => string.Concat(si.Descendants(Main + "t").Select(t => t.Value))).ToList();
        }

        var sheet = zip.GetEntry("xl/worksheets/sheet1.xml") ?? throw new InvalidDataException("В файле нет листа");
        if (sheet.Length > 10_000_000) throw new InvalidDataException("Слишком большой лист");
        using var stream = sheet.Open();

        var rows = new List<string[]>();
        foreach (var row in XDocument.Load(stream).Descendants(Main + "row"))
        {
            var cells = new List<string>();
            foreach (var c in row.Elements(Main + "c"))
            {
                var letters = new string(((string?)c.Attribute("r") ?? "").TakeWhile(char.IsLetter).ToArray());
                var index = letters.Aggregate(0, (n, ch) => n * 26 + (char.ToUpperInvariant(ch) - 'A' + 1)) - 1;
                if (index is < 0 or > 100) index = cells.Count;
                while (cells.Count < index) cells.Add("");

                var type = (string?)c.Attribute("t");
                var value = c.Element(Main + "v")?.Value ?? "";
                if (type == "s" && int.TryParse(value, out var i) && i < shared.Count) value = shared[i];
                else if (type == "inlineStr") value = string.Concat(c.Descendants(Main + "t").Select(t => t.Value));
                cells.Add(value.Trim());
            }
            if (cells.Any(x => x.Length > 0)) rows.Add(cells.ToArray());
        }
        return rows;
    }

    public static byte[] Write(IEnumerable<string[]> rows)
    {
        using var memory = new MemoryStream();
        using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            void Add(string path, string xml)
            {
                using var w = new StreamWriter(zip.CreateEntry(path).Open(), new UTF8Encoding(false));
                w.Write("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" + xml);
            }

            const string pkg = "http://schemas.openxmlformats.org/package/2006/";
            const string rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

            Add("[Content_Types].xml", $"<Types xmlns=\"{pkg}content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/><Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/></Types>");
            Add("_rels/.rels", $"<Relationships xmlns=\"{pkg}relationships\"><Relationship Id=\"rId1\" Type=\"{rel}/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
            Add("xl/workbook.xml", $"<workbook xmlns=\"{Main.NamespaceName}\" xmlns:r=\"{rel}\"><sheets><sheet name=\"Лист1\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
            Add("xl/_rels/workbook.xml.rels", $"<Relationships xmlns=\"{pkg}relationships\"><Relationship Id=\"rId1\" Type=\"{rel}/worksheet\" Target=\"worksheets/sheet1.xml\"/></Relationships>");

            var data = new StringBuilder();
            foreach (var row in rows)
            {
                data.Append("<row>");
                foreach (var cell in row)
                    data.Append("<c t=\"inlineStr\"><is><t xml:space=\"preserve\">").Append(SecurityElement.Escape(cell)).Append("</t></is></c>");
                data.Append("</row>");
            }
            Add("xl/worksheets/sheet1.xml", $"<worksheet xmlns=\"{Main.NamespaceName}\"><sheetData>{data}</sheetData></worksheet>");
        }
        return memory.ToArray();
    }
}
