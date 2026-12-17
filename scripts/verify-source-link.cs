// Inspect the actual package, not the compiler's loose build outputs.
using System.IO.Compression;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text.Json;
using System.Xml.Linq;

if (args.Length != 2 || !System.Text.RegularExpressions.Regex.IsMatch(args[1], "^[0-9a-f]{40}$"))
    throw new ArgumentException("Expected a package path and a full Git commit SHA.");

using var package = ZipFile.OpenRead(args[0]);
using var manifest = package.GetEntry("AutoSpan.nuspec")!.Open();
var repository = XDocument.Load(manifest).Descendants().Single(e => e.Name.LocalName == "repository");
if ((string?)repository.Attribute("commit") != args[1])
    throw new InvalidDataException("NuGet repository commit does not match the requested revision.");

using var analyzer = package.GetEntry("analyzers/dotnet/cs/AutoSpan.dll")!.Open();
using var image = new MemoryStream();
analyzer.CopyTo(image);
image.Position = 0;
using var pe = new PEReader(image);
var entry = pe.ReadDebugDirectory().SingleOrDefault(e => e.Type == DebugDirectoryEntryType.EmbeddedPortablePdb);
if (entry.Type != DebugDirectoryEntryType.EmbeddedPortablePdb)
    throw new InvalidDataException("Packaged analyzer has no embedded portable PDB.");

using var symbols = pe.ReadEmbeddedPortablePdbDebugDirectoryData(entry);
var reader = symbols.GetMetadataReader();
var sourceLink = new Guid("CC110556-A091-4D38-9FEC-25AB9A351A6A");
var record = reader.CustomDebugInformation.Select(h => reader.GetCustomDebugInformation(h))
    .Single(info => reader.GetGuid(info.Kind) == sourceLink);
using var mapping = JsonDocument.Parse(reader.GetBlobBytes(record.Value));
var pattern = mapping.RootElement.GetProperty("documents").GetProperty("/_/*").GetString();
var prefix = $"https://raw.githubusercontent.com/elhosayny/AutoSpan/{args[1]}/";
if (pattern != prefix + "*")
    throw new InvalidDataException("Source Link must point to the exact AutoSpan revision.");

const string path = "src/AutoSpan/TracingGenerator.cs";
var document = reader.Documents.Select(h => reader.GetDocument(h))
    .Single(d => reader.GetString(d.Name) == "/_/" + path);
using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
var source = await client.GetByteArrayAsync(prefix + path);
if (reader.GetGuid(document.HashAlgorithm) != new Guid("8829D00F-11B8-4213-878B-770E8597AC16") ||
    !SHA256.HashData(source).SequenceEqual(reader.GetBlobBytes(document.Hash)))
    throw new InvalidDataException("Source checksum mismatch. Check checkout line endings and local edits.");
Console.WriteLine($"Verified embedded symbols and source checksum: {prefix}{path}");
