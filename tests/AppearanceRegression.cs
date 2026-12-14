using System;
using System.Collections.Generic;
using System.IO;
using OC2DIYChef;

static class AppearanceRegression
{
    internal static void Check(bool valid, string scenario)
    {
        if (!valid) throw new Exception(scenario);
    }

    static AppearanceSource Sample(string root, string body = "Chef_Base")
    {
        Directory.CreateDirectory(root);
        foreach (string file in new[] { "Head.obj", "Body_Top.obj", "t_Head.png", "m_Head.txt" })
            File.WriteAllText(Path.Combine(root, file), "test");
        return new AppearanceSource(root, body, null, key => key == "Head" || key == "Body_Top");
    }

    static void Sources(string root)
    {
        var a = Sample(Path.Combine(root, "A"));
        var b = Sample(Path.Combine(root, "B"));
        File.WriteAllText(Path.Combine(b.DirectoryPath, "INFO"), "ID=7");
        File.WriteAllText(Path.Combine(b.DirectoryPath, "t_Unused.png"), "other");
        File.WriteAllText(Path.Combine(b.DirectoryPath, "Preview.obj"), "other");
        string original = a.Compute();
        Check(original == b.Compute(), "ignore unrelated files, folder and ID");
        Check(original != Sample(b.DirectoryPath, "Chef_Other").Compute(), "resolved body");
        foreach (string file in new[] { "Head.obj", "t_Head.png", "m_Head.txt" })
        {
            string path = Path.Combine(b.DirectoryPath, file);
            File.WriteAllText(path, "edit");
            Check(original != b.Compute(), file);
            File.WriteAllText(path, "test");
        }
        File.WriteAllText(Path.Combine(b.DirectoryPath, "t_Body.png"), "test");
        Check(original != b.Compute(), "effective fallback changes even if bytes coincide");
        File.WriteAllText(Path.Combine(b.DirectoryPath, "Body_Top.obj"), "");
        string empty = b.Compute();
        File.Delete(Path.Combine(b.DirectoryPath, "Body_Top.obj"));
        Check(empty != b.Compute(), "empty mesh differs from absent mesh");

        var hats = new List<AppearanceSource>();
        foreach (string name in new[] { "HatOne", "HatTwo" })
        {
            string dir = Directory.CreateDirectory(Path.Combine(root, name)).FullName;
            foreach (string file in new[] { name + ".obj", "t_" + name + ".png", "m_" + name + ".txt" })
                File.WriteAllText(Path.Combine(dir, file), "same");
            hats.Add(new AppearanceSource(dir, null, name, null));
        }
        Check(hats[0].Compute() == hats[1].Compute(), "renamed hats");
        File.WriteAllText(Path.Combine(hats[1].DirectoryPath, "HatTwo.obj"), "edit");
        Check(hats[0].Compute() != hats[1].Compute(), "hat mesh changes");

        var cold = new SourceIndex(new[] { a, b }, root);
        Check(a.Hash == null, "no blocking scan at construction");
        cold.Scan();
        string index = Path.Combine(root, "catalog", "sources.tsv");
        Check(File.Exists(index) && a.Hash == original, "cold index");
        string mesh = Path.Combine(a.DirectoryPath, "Head.obj");
        DateTime stamp = File.GetLastWriteTimeUtc(mesh);
        File.WriteAllText(mesh, "edit");
        File.SetLastWriteTimeUtc(mesh, stamp);
        var current = new AppearanceSource(a.DirectoryPath, a.Body, null, k => true);
        var warm = new SourceIndex(new[] { b, current }, root);
        warm.Prioritize(original);
        warm.Scan();
        Check(current.Hint == original && current.Hash != null && current.Hash != original, "same-size same-time edit");
        File.WriteAllText(index, "broken");
        new SourceIndex(new[] { current }, root).Scan();
        Check(File.ReadAllText(index).Contains(current.Hash), "repair index");
        Console.WriteLine("PASS source manifests and index recovery");
    }

    static void Main()
    {
        string root = Path.Combine(Path.GetTempPath(), "appearance-" + Guid.NewGuid().ToString("N"));
        try { Sources(root); }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }
}
