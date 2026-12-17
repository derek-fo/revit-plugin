using Microsoft.Extensions.FileProviders;
using Prancheta.Regras;

var raiz = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), ".."));
var mensagens = new Mensagens(Cidade.LerPasta(Path.Combine(raiz, "cidades")));
var app = WebApplication.Create(args);
var arquivos = new PhysicalFileProvider(Path.Combine(raiz, "ui", "dist"));
app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = arquivos });
app.UseStaticFiles(new StaticFileOptions { FileProvider = arquivos });
app.MapPost("/api", async (HttpRequest req) =>
{
    var p = Mensagens.Ler(await new StreamReader(req.Body).ReadToEndAsync());
    try { return Results.Text(mensagens.Responder(p, noRevit: false), "application/json"); }
    catch (Exception e) { return Results.Text(Mensagens.Falha(p.Id, e.Message), "application/json"); }
});
Console.WriteLine("Abra http://localhost:5080 no navegador.");
app.Run("http://localhost:5080");
