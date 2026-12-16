using System.IO.Compression;
using System.Reflection;
using System.Text.Json.Nodes;

// 用法: ModPacker <modDir> <stageDir> <outputZip>
var modDir = Path.GetFullPath(args[0]);
var stageDir = Path.GetFullPath(args[1]);
var zipPath = Path.GetFullPath(args[2]);

var config = JsonNode.Parse(File.ReadAllText(Path.Combine(modDir, "pack.json")))!;
var hostDir = config["host"]?.GetValue<string>() ?? @"C:\Program Files\Everywhere";

// 直接借宿主的 Packaging 程序集生成/校验 mod.json，避免手写清单与宿主实现漂移。
var packaging = Assembly.LoadFrom(Path.Combine(hostDir, "Everywhere.Modding.Packaging.dll"));
var manifestType = packaging.GetType("Everywhere.Modding.Packaging.ModManifest", throwOnError: true)!;
var entryType = packaging.GetType("Everywhere.Modding.Packaging.UniversalModEntry", throwOnError: true)!;
var licenseType = packaging.GetType("Everywhere.Modding.Packaging.ModLicense", throwOnError: true)!;
var manifestFileType = packaging.GetType("Everywhere.Modding.Packaging.ModManifestFile", throwOnError: true)!;

var entry = Activator.CreateInstance(entryType)!;
Set(entry, "Type", (config["entryType"]?.GetValue<string>()));
Set(entry, "Assembly", (config["assembly"]?.GetValue<string>()));
Set(entry, "Assemblies", new[] { config["assembly"]!.GetValue<string>() });
Set(entry, "Framework", (config["framework"]?.GetValue<string>()));
Set(entry, "HostVersion", (config["hostVersion"]?.GetValue<string>()));
Set(entry, "ModApiVersion", (config["modApiVersion"]?.GetValue<string>()));

var license = Activator.CreateInstance(licenseType)!;
Set(license, "Spdx", config["license"]!["spdx"]!.GetValue<string>());
Set(license, "File", config["license"]!["file"]!.GetValue<string>());

var manifest = Activator.CreateInstance(manifestType)!;
Set(manifest, "SchemaVersion", 1);
Set(manifest, "Id", (config["id"]?.GetValue<string>()));
Set(manifest, "Version", (config["version"]?.GetValue<string>()));
Set(manifest, "Author", (config["author"]?.GetValue<string>()));
Set(manifest, "Name", ToDict(config["name"]!));
Set(manifest, "Description", ToDict(config["description"]!));
Set(manifest, "Readme", ToDict(config["readme"]!));
Set(manifest, "Icon", (config["icon"]?.GetValue<string>()));
Set(manifest, "License", license);
Set(manifest, "Entry", entry);

var validate = manifestFileType.GetMethod("Validate", BindingFlags.Public | BindingFlags.Static)!;
try
{
    validate.Invoke(null, new[] { manifest });
}
catch (TargetInvocationException ex)
{
    Console.Error.WriteLine($"[ModPacker] mod.json 校验失败: {ex.InnerException?.Message}");
    return 1;
}

var write = manifestFileType.GetMethod("Write", BindingFlags.Public | BindingFlags.Static)!;
write.Invoke(null, new[] { stageDir, manifest });

if (File.Exists(zipPath))
{
    File.Delete(zipPath);
}

ZipFile.CreateFromDirectory(stageDir, zipPath, CompressionLevel.Optimal, includeBaseDirectory: false);
Console.WriteLine($"[ModPacker] staged: {stageDir}");
Console.WriteLine($"[ModPacker] packed: {zipPath} ({new FileInfo(zipPath).Length / 1024} KiB)");
return 0;

static Dictionary<string, string> ToDict(JsonNode node) =>
    node.AsObject().ToDictionary(p => p.Key, p => p.Value!.GetValue<string>());

static void Set(object target, string property, object? value)
{
    var prop = target.GetType().GetProperty(property, BindingFlags.Public | BindingFlags.Instance)
               ?? throw new InvalidOperationException($"未知清单属性: {property}");
    prop.SetValue(target, value);
}


