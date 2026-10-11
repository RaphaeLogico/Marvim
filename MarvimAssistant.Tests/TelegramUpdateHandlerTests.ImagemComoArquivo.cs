using Telegram.Bot.Types;

namespace MarvimAssistant.Tests;

public sealed partial class TelegramUpdateHandlerTests
{
    private static readonly byte[] OriginalPng = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x01, 0x02];

    /// <summary>Uma imagem enviada "como arquivo": o Telegram a entrega como <c>Document</c>, sem recompressão.</summary>
    private Update DocumentUpdate(string? fileName, string? mimeType, string? caption = null, int messageId = 1234, long? fileSize = 5_000_000)
    {
        _arquivos.With("doc-1", OriginalPng);
        var update = NonTextUpdate(m =>
        {
            m.Document = new Document { FileId = "doc-1", FileUniqueId = "ud", FileName = fileName, MimeType = mimeType, FileSize = fileSize };
            m.Caption = caption;
        });
        update.Message!.Id = messageId;
        return update;
    }

    private Task<Resposta> SendDocument(string? fileName, string? mimeType, string? caption = null) =>
        _handler.HandleAsync(DocumentUpdate(fileName, mimeType, caption), CancellationToken.None);

    [Fact]
    public async Task Imagem_como_arquivo_vira_Nota_com_o_Anexo_original_e_a_extensao_do_nome()
    {
        var reply = await SendDocument("print.png", "image/png");

        Assert.Equal(Resposta.Texto("✅ Nota criada"), reply);
        Assert.Equal(["2026-10-08 1432 - Imagem.png"], AnexoFiles());
        Assert.Equal(OriginalPng, await File.ReadAllBytesAsync(Path.Combine(AnexosFolder, "2026-10-08 1432 - Imagem.png")));
        Assert.Equal(
            "---\ncreated: 2026-10-08T14:32:05+01:00\nsource: telegram\ntelegram_message_id: 1234\n---\n\n" +
            "![[Anexos/2026-10-08 1432 - Imagem.png]]",
            await File.ReadAllTextAsync(AssertNoteExists("2026-10-08 1432 - Imagem.md")));
        Assert.Equal(["doc-1"], _arquivos.Downloads);
    }

    [Fact]
    public async Task Legenda_da_imagem_como_arquivo_faz_o_papel_do_texto()
    {
        await SendDocument("recibo.png", "image/png", "Recibo do mercado #financas");

        var note = AssertNoteExists("2026-10-08 1432 - Recibo do mercado.md");
        var content = await File.ReadAllTextAsync(note);
        Assert.Contains("categorias: [\"[[Financas]]\"]", content);
        Assert.EndsWith("Recibo do mercado #financas\n\n![[Anexos/2026-10-08 1432 - Recibo do mercado.png]]", content);
    }

    [Theory]
    [InlineData("foto.jpg", "image/jpeg", ".jpg")]
    [InlineData("FOTO.JPEG", "image/jpeg", ".jpeg")] // a extensão do nome vale, em minúsculas
    [InlineData("quadro.webp", "image/webp", ".webp")]
    [InlineData("animacao.gif", "image/gif", ".gif")]
    [InlineData("IMG_0001.HEIC", "image/heic", ".heic")]
    [InlineData(null, "image/png", ".png")] // sem nome, vale o tipo
    [InlineData(null, "image/jpeg", ".jpg")]
    [InlineData(null, "image/webp", ".webp")]
    [InlineData(null, "image/gif", ".gif")]
    [InlineData(null, "image/heic", ".heic")]
    [InlineData("imagem", "image/heic", ".heic")] // nome sem extensão: vale o tipo
    [InlineData("foto.exe", "image/png", ".png")] // uma extensão que não é de imagem não vai para o Vault: vale o tipo
    [InlineData("foto.png.exe", "image/png", ".png")]
    [InlineData("foto.", "image/jpeg", ".jpg")]
    [InlineData(null, "image/x-estranho", ".img")] // tipo de imagem que não conhecemos
    [InlineData("foto.xyz", "image/x-estranho", ".img")]
    [InlineData(null, "IMAGE/PNG", ".png")] // o tipo MIME não distingue maiúsculas
    [InlineData("scan.tif", "image/tiff", ".tif")]
    [InlineData(null, "image/tiff", ".tiff")]
    [InlineData(null, "image/bmp", ".bmp")]
    [InlineData(null, "image/avif", ".avif")]
    [InlineData(null, "image/heif", ".heif")]
    [InlineData("desenho.svg", "image/svg+xml", ".img")] // SVG pode carregar script: não é uma imagem que o Marvim guarda como tal
    public async Task Extensao_do_Anexo_vem_do_nome_do_arquivo_e_na_falta_dele_do_tipo(string? fileName, string mimeType, string expectedExtension)
    {
        var reply = await SendDocument(fileName, mimeType);

        Assert.Equal(Resposta.Texto("✅ Nota criada"), reply);
        Assert.Equal([$"2026-10-08 1432 - Imagem{expectedExtension}"], AnexoFiles());
        Assert.EndsWith($"![[Anexos/2026-10-08 1432 - Imagem{expectedExtension}]]", await File.ReadAllTextAsync(AssertNoteExists("2026-10-08 1432 - Imagem.md")));
    }

    [Theory]
    [InlineData("contrato.pdf", "application/pdf")]
    [InlineData("pacote.zip", "application/zip")]
    [InlineData("video.mp4", "video/mp4")]
    [InlineData("musica.mp3", "audio/mpeg")]
    [InlineData("nota.txt", "text/plain")]
    [InlineData("sem-tipo", null)]
    [InlineData("estranho", "image")] // não é "image/…"
    [InlineData("foto.png", "imagem/png")]
    public async Task Documento_que_nao_e_imagem_e_recusado_sem_baixar_nada(string? fileName, string? mimeType)
    {
        var reply = await SendDocument(fileName, mimeType, "legenda");

        Assert.Equal(Resposta.Texto("Por enquanto só aceito texto e imagens"), reply);
        Assert.Empty(InboxFiles());
        Assert.Empty(AnexoFiles());
        Assert.Empty(_arquivos.Downloads);
    }

    [Fact]
    public async Task Video_voz_sticker_audio_nota_de_video_e_animacao_continuam_recusados_com_o_texto_novo()
    {
        var video = NonTextUpdate(m => m.Video = new Video { FileId = "v", FileUniqueId = "uv", Width = 1, Height = 1, Duration = 1 });
        var voice = NonTextUpdate(m => m.Voice = new Voice { FileId = "f", FileUniqueId = "u", Duration = 1 });
        var sticker = NonTextUpdate(m => m.Sticker = AnySticker());

        var audio = NonTextUpdate(m => m.Audio = new Audio { FileId = "a", FileUniqueId = "ua", Duration = 1 });
        var videoNote = NonTextUpdate(m => m.VideoNote = new VideoNote { FileId = "vn", FileUniqueId = "uvn", Length = 1, Duration = 1 });
        // O GIF do Telegram chega como Animation, com o Document preenchido; em geral é MP4, não imagem.
        var animation = NonTextUpdate(m =>
        {
            m.Animation = new Animation { FileId = "an", FileUniqueId = "uan", Width = 1, Height = 1, Duration = 1 };
            m.Document = new Document { FileId = "an", FileUniqueId = "uan", MimeType = "video/mp4" };
        });

        foreach (var update in new[] { video, voice, sticker, audio, videoNote, animation })
            Assert.Equal(Resposta.Texto("Por enquanto só aceito texto e imagens"), await _handler.HandleAsync(update, CancellationToken.None));

        Assert.Empty(InboxFiles());
        Assert.Empty(_arquivos.Downloads);
    }

    [Fact]
    public async Task Imagem_como_arquivo_de_outro_usuario_e_ignorada_sem_baixar_nada()
    {
        var update = DocumentUpdate("print.png", "image/png");
        update.Message!.From = new User { Id = 999, FirstName = "Intruso" };

        var reply = await _handler.HandleAsync(update, CancellationToken.None);

        Assert.Equal(Resposta.Nenhuma, reply);
        Assert.Empty(_arquivos.Downloads);
    }

    [Fact]
    public async Task Imagem_como_arquivo_reprocessada_nao_baixa_de_novo()
    {
        await SendDocument("print.png", "image/png");

        var again = await SendDocument("print.png", "image/png");

        Assert.Equal(Resposta.Texto("✅ Nota criada"), again);
        Assert.Single(AnexoFiles());
        Assert.Single(_arquivos.Downloads);
    }
}
