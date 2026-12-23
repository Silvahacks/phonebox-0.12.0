using System.Net.Http.Headers;
using System.Diagnostics;
using System.Net.Http.Json;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.AspNetCore.Http;

namespace PhoneBox.Agent;

/// <summary>IA do painel. As chaves ficam em keys.env, ao lado do .exe, e nunca saem do PC.</summary>
public static class AiChat
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(25) };

    public static async Task<IResult> Ask(string? p, string? q, ConfigStore cfg, CancellationToken ct)
    {
        var file = Path.Combine(Path.GetDirectoryName(Environment.ProcessPath) ?? ".", "keys.env");
        if (!File.Exists(file)) return Text("Falta o arquivo keys.env ao lado do PhoneBoxAgent.exe no PC.");
        var env = File.ReadAllLines(file).Select(l => l.Split('=', 2)).Where(a => a.Length == 2)
            .ToDictionary(a => a[0].Trim(), a => a[1].Trim());
        if (string.IsNullOrWhiteSpace(q) || q.Length > 1500) return Text("Pergunta vazia ou longa demais.");
        var nv = p == "nvidia";
        var pre = nv ? "NVIDIA" : "GOOGLE";
        if (!env.TryGetValue(pre + "_KEY", out var key) || !env.TryGetValue(pre + "_MODEL", out var model))
            return Text("keys.env incompleto.");
        var url = nv ? "https://integrate.api.nvidia.com/v1/chat/completions"
            : "https://generativelanguage.googleapis.com/v1beta/openai/chat/completions";
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, url)
            {
                Content = JsonContent.Create(new Dictionary<string, object>
                {
                    ["model"] = model,
                    ["messages"] = new[] { new { role = "system", content = Rules }, new { role = "user", content = q } },
                    ["max_tokens"] = 1200,
                    [nv ? "temperature" : "reasoning_effort"] = nv ? 0.3 : "low"
                })
            };
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
            using var res = await Http.SendAsync(req, ct);
            if (!res.IsSuccessStatusCode) return Text($"Erro da API: {(int)res.StatusCode}");
            using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync(ct));
            var raw = doc.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString() ?? "";
            var control = cfg.Get().Pages.Where(x => x.Enabled).SelectMany(x => x.Widgets ?? [])
                .Any(w => w.Type == "ai" && w.Bool("control") == true);
            return Text(Run(raw, control));
        }
        catch (Exception e)
        {
            return Text(e is TaskCanceledException ? "A IA demorou demais. Troque o modelo no widget ou tente de novo." : "Falha: " + e.GetType().Name);
        }
    }

    private const string Rules = "Voce e um assistente que responde em portugues. Responda SOMENTE com JSON: "
        + "{\"reply\":\"texto curto\",\"actions\":[]}. Acoes possiveis, apenas quando o usuario pedir: "
        + "{\"type\":\"open\",\"url\":\"https://...\"}, {\"type\":\"search\",\"query\":\"...\"}, "
        + "{\"type\":\"type\",\"text\":\"texto a digitar na janela em foco\"}, "
        + "{\"type\":\"file\",\"name\":\"nota.txt\",\"content\":\"...\"}.";

    // so abre http/https e so cria arquivos de texto novos em Downloads\PhoneBox: a IA nao executa programas
    private static string Run(string raw, bool control)
    {
        int a = raw.IndexOf('{'), b = raw.LastIndexOf('}');
        if (a < 0 || b <= a) return raw;
        try
        {
            using var doc = JsonDocument.Parse(raw[a..(b + 1)]);
            var reply = doc.RootElement.GetProperty("reply").GetString() ?? "";
            if (!doc.RootElement.TryGetProperty("actions", out var list) || list.GetArrayLength() == 0) return reply;
            if (!control) return reply + "\n(Ative 'Permitir que a IA controle o computador' no widget.)";
            foreach (var x in list.EnumerateArray().Take(3))
            {
                string S(string n) => x.TryGetProperty(n, out var v) ? v.GetString() ?? "" : "";
                if (S("type") == "open" && Uri.TryCreate(S("url"), UriKind.Absolute, out var u) && u.Scheme is "http" or "https")
                    Open(u.AbsoluteUri);
                else if (S("type") == "search")
                    Open("https://www.google.com/search?q=" + Uri.EscapeDataString(S("query")));
                else if (S("type") == "type")
                    Write(S("text"));
                else if (S("type") == "file")
                {
                    var name = Path.GetFileName(S("name"));
                    if (Path.GetExtension(name).ToLowerInvariant() is not (".txt" or ".md" or ".csv" or ".json")) name += ".txt";
                    var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "PhoneBox");
                    Directory.CreateDirectory(dir);
                    var path = Path.Combine(dir, name.TrimStart('.'));
                    if (File.Exists(path)) path = Path.Combine(dir, $"{DateTime.Now:HHmmss}-{name.TrimStart('.')}");
                    File.WriteAllText(path, S("content"));
                    reply += "\nArquivo criado em Downloads\\PhoneBox.";
                }
            }
            return reply;
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or IOException)
        {
            return raw;
        }
    }

    [StructLayout(LayoutKind.Explicit, Size = 40)]
    private struct Input
    {
        [FieldOffset(0)] public uint Type;
        [FieldOffset(10)] public ushort Scan;
        [FieldOffset(12)] public uint Flags;
    }

    [DllImport("user32.dll")]
    private static extern uint SendInput(uint count, Input[] inputs, int size);

    // digita caractere por caractere (Unicode) na janela em foco; quebras de linha viram espaco, sem Enter
    private static void Write(string text)
    {
        if (!OperatingSystem.IsWindows()) return;
        foreach (var c in text.ReplaceLineEndings(" ").Take(1000))
            SendInput(2, [new Input { Type = 1, Scan = c, Flags = 4 }, new Input { Type = 1, Scan = c, Flags = 6 }], 40);
    }

    private static void Open(string url) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });

    private static IResult Text(string text) => Results.Json(new { text });
}
