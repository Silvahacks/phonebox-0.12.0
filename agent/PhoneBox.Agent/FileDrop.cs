using System.Security.Cryptography;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;

namespace PhoneBox.Agent;

/// <summary>Envio de arquivos PC e celular na rede local, pasta Downloads/PhoneBox, porta 8788.</summary>
public static class FileDrop
{
    private const string Page = """
<!doctype html><meta charset=utf-8><meta name=viewport content="width=device-width,initial-scale=1"><title>Arquivos</title>
<style>body{margin:0 auto;max-width:600px;padding:16px;background:#0f1115;color:#eee;font:16px system-ui}#d{display:block;border:2px dashed #556;border-radius:14px;padding:40px;text-align:center}a{display:block;padding:12px;margin:6px 0;background:#1d212a;border-radius:10px;color:#eee}</style>
<label id=d>Arraste arquivos aqui ou toque para escolher<input id=f type=file multiple hidden></label><p id=s></p><div id=l></div>
<script>
const k=location.search,$=i=>document.getElementById(i);
async function list(){const r=await fetch('/list'+k);if(!r.ok)return $('s').textContent='Código inválido';
$('l').replaceChildren(...(await r.json()).map(n=>{const a=document.createElement('a');a.textContent=n;a.href='/get'+k+'&n='+encodeURIComponent(n);return a}))}
async function send(files){for(const f of files){$('s').textContent='Enviando '+f.name;const r=await fetch('/put'+k+'&n='+encodeURIComponent(f.name),{method:'POST',body:f});$('s').textContent=r.ok?'Enviado':'Falhou'}list()}
$('f').onchange=e=>send(e.target.files);
ondragover=e=>e.preventDefault();ondrop=e=>{e.preventDefault();send(e.dataTransfer.files)};
list();setInterval(list,5000);
</script>
""";

    public static void Start()
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "PhoneBox");
        Directory.CreateDirectory(dir);
        var keyFile = Path.Combine(dir, ".codigo");
        if (!File.Exists(keyFile)) File.WriteAllText(keyFile, Convert.ToHexString(RandomNumberGenerator.GetBytes(8)));
        var key = File.ReadAllText(keyFile).Trim();

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://0.0.0.0:8788");
        builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = 4L << 30);
        var web = builder.Build();

        bool Ok(HttpRequest r) => r.Query["k"] == key;
        string Full(HttpRequest r) => Path.Combine(dir, Path.GetFileName(r.Query["n"].ToString()));

        web.MapGet("/", () => Results.Content(Page, "text/html; charset=utf-8"));
        web.MapGet("/list", (HttpRequest r) => Ok(r)
            ? Results.Json(Directory.GetFiles(dir).Select(Path.GetFileName).Where(n => !n!.StartsWith('.')))
            : Results.Unauthorized());
        web.MapGet("/get", (HttpRequest r) => Ok(r) && File.Exists(Full(r))
            ? Results.File(Full(r), "application/octet-stream", Path.GetFileName(Full(r)))
            : Results.NotFound());
        web.MapPost("/put", async (HttpRequest r) =>
        {
            var name = Path.GetFileName(r.Query["n"].ToString());
            if (!Ok(r) || name.Length == 0 || name.StartsWith('.')) return Results.BadRequest();
            var path = Full(r);
            if (File.Exists(path)) path = Path.Combine(dir, $"{DateTime.Now:HHmmss}-{name}");
            await using var file = File.Create(path);
            await r.Body.CopyToAsync(file);
            return Results.Ok();
        });

        var ips = System.Net.Dns.GetHostAddresses(System.Net.Dns.GetHostName())
            .Where(a => a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork);
        File.WriteAllLines(Path.Combine(dir, "ENDERECO.txt"), ips.Select(a => $"http://{a}:8788/?k={key}"));
        _ = web.RunAsync();
    }
}
