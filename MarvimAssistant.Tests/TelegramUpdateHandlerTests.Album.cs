using Telegram.Bot.Types;

namespace MarvimAssistant.Tests;

public sealed partial class TelegramUpdateHandlerTests
{
    private const string Stem = "2026-10-08 1432 - ";

    /// <summary>Uma foto de um álbum: o Telegram entrega cada foto numa mensagem, todas com o mesmo <c>media_group_id</c>.</summary>
    private Task<Resposta> AlbumPhoto(int messageId, byte content, string? caption = null, string group = "G1")
    {
        var fileId = $"album-{messageId}";
        _arquivos.With(fileId, content);
        return _handler.HandleAsync(PhotoUpdate(caption, messageId, bigFileId: fileId, mediaGroupId: group), CancellationToken.None);
    }

    private string AlbumNotePath(string title) => Path.Combine(Inbox, $"{Stem}{title}.md");

    [Fact]
    public async Task Album_de_tres_fotos_vira_uma_Nota_com_tres_Anexos_na_ordem_e_uma_resposta()
    {
        var first = await AlbumPhoto(1, 0x01, "Recibo do mercado");
        var second = await AlbumPhoto(2, 0x02);
        var third = await AlbumPhoto(3, 0x03);

        Assert.Equal(Resposta.Texto("✅ Nota criada"), first);
        Assert.Equal(Resposta.Nenhuma, second);
        Assert.Equal(Resposta.Nenhuma, third);
        Assert.Equal(
            "---\ncreated: 2026-10-08T14:32:05+01:00\nsource: telegram\ntelegram_message_id: 1\n" +
            "telegram_media_group_id: G1\ntelegram_message_ids: [1, 2, 3]\n---\n\nRecibo do mercado\n\n" +
            "![[Anexos/2026-10-08 1432 - Recibo do mercado.jpg]]\n" +
            "![[Anexos/2026-10-08 1432 - Recibo do mercado (2).jpg]]\n" +
            "![[Anexos/2026-10-08 1432 - Recibo do mercado (3).jpg]]",
            await File.ReadAllTextAsync(AlbumNotePath("Recibo do mercado")));
        Assert.Single(InboxFiles());
        Assert.Equal([0x01], await File.ReadAllBytesAsync(Path.Combine(AnexosFolder, $"{Stem}Recibo do mercado.jpg")));
        Assert.Equal([0x02], await File.ReadAllBytesAsync(Path.Combine(AnexosFolder, $"{Stem}Recibo do mercado (2).jpg")));
        Assert.Equal([0x03], await File.ReadAllBytesAsync(Path.Combine(AnexosFolder, $"{Stem}Recibo do mercado (3).jpg")));
    }

    [Fact]
    public async Task Album_sem_legenda_vira_uma_Nota_chamada_Imagem_so_com_as_imagens()
    {
        await AlbumPhoto(1, 0x01);
        await AlbumPhoto(2, 0x02);

        Assert.Equal(
            "---\ncreated: 2026-10-08T14:32:05+01:00\nsource: telegram\ntelegram_message_id: 1\n" +
            "telegram_media_group_id: G1\ntelegram_message_ids: [1, 2]\n---\n\n" +
            "![[Anexos/2026-10-08 1432 - Imagem.jpg]]\n![[Anexos/2026-10-08 1432 - Imagem (2).jpg]]",
            await File.ReadAllTextAsync(AlbumNotePath("Imagem")));
    }

    [Fact]
    public async Task Legenda_que_chega_na_segunda_foto_entra_antes_das_imagens_com_Categoria_e_Hub_sem_renomear_a_Nota()
    {
        await AlbumPhoto(1, 0x01);

        var second = await AlbumPhoto(2, 0x02, "Recibo #financas");

        Assert.Equal(Resposta.Nenhuma, second);
        Assert.Equal(
            "---\ncreated: 2026-10-08T14:32:05+01:00\nsource: telegram\ntelegram_message_id: 1\n" +
            "telegram_media_group_id: G1\ntelegram_message_ids: [1, 2]\ntags: [financas]\ncategorias: [\"[[Financas]]\"]\n---\n\n" +
            "Recibo #financas\n\n" +
            "![[Anexos/2026-10-08 1432 - Imagem.jpg]]\n![[Anexos/2026-10-08 1432 - Imagem (2).jpg]]",
            await File.ReadAllTextAsync(AlbumNotePath("Imagem")));
        Assert.True(File.Exists(Path.Combine(_vault, "Hubs", "Financas.md")));
        Assert.Single(InboxFiles());
    }

    [Fact]
    public async Task Hashtags_de_uma_legenda_posterior_se_juntam_as_que_a_Nota_ja_tem_sem_repetir()
    {
        await AlbumPhoto(1, 0x01, "#trabalho");

        await AlbumPhoto(2, 0x02, "#Trabalho #financas");

        var content = await File.ReadAllTextAsync(AlbumNotePath("Imagem"));
        Assert.Contains("\ntags: [trabalho, financas]\n", content);
        Assert.Contains("\ncategorias: [\"[[Trabalho]]\", \"[[Financas]]\"]\n", content);
        Assert.Contains("\n\n#trabalho\n\n#Trabalho #financas\n\n![[Anexos/", content); // a legenda nova vira outro parágrafo antes das imagens
    }

    [Fact]
    public async Task Foto_do_meio_reprocessada_nao_baixa_nem_grava_de_novo_e_nao_responde()
    {
        await AlbumPhoto(1, 0x01, "Recibo");
        await AlbumPhoto(2, 0x02);
        await AlbumPhoto(3, 0x03);
        var before = await File.ReadAllTextAsync(AlbumNotePath("Recibo"));
        var downloads = _arquivos.Downloads.Count;

        var again = await AlbumPhoto(2, 0x02);

        Assert.Equal(Resposta.Nenhuma, again);
        Assert.Equal(downloads, _arquivos.Downloads.Count);
        Assert.Equal(3, AnexoFiles().Length);
        Assert.Equal(before, await File.ReadAllTextAsync(AlbumNotePath("Recibo")));
    }

    [Fact]
    public async Task Primeira_foto_reprocessada_responde_como_da_primeira_vez_sem_mudar_nada()
    {
        await AlbumPhoto(1, 0x01, "Recibo #financas");
        await AlbumPhoto(2, 0x02);
        var before = await File.ReadAllTextAsync(AlbumNotePath("Recibo"));

        var again = await AlbumPhoto(1, 0x01, "Recibo #financas");

        Assert.Equal(Resposta.Texto("✅ Nota criada · Financas"), again);
        Assert.Equal(before, await File.ReadAllTextAsync(AlbumNotePath("Recibo")));
        Assert.Equal(2, AnexoFiles().Length);
    }

    [Fact]
    public async Task Nota_editada_a_mao_entre_duas_fotos_preserva_o_que_o_usuario_escreveu()
    {
        await AlbumPhoto(1, 0x01, "Recibo");
        var path = AlbumNotePath("Recibo");
        var edited = (await File.ReadAllTextAsync(path))
            .Replace("telegram_message_ids: [1]\n", "telegram_message_ids: [1]\nprioridade: alta\n")
            + "\n\nminha observação";
        await File.WriteAllTextAsync(path, edited);

        await AlbumPhoto(2, 0x02);

        var content = await File.ReadAllTextAsync(path);
        Assert.Contains("\nprioridade: alta\n", content);
        Assert.Contains("\ntelegram_message_ids: [1, 2]\n", content);
        Assert.Contains("\n\nminha observação\n", content);
        Assert.EndsWith("![[Anexos/2026-10-08 1432 - Recibo (2).jpg]]", content);
    }

    [Fact]
    public async Task Nota_com_quebras_de_linha_do_Windows_continua_com_elas()
    {
        await AlbumPhoto(1, 0x01, "Recibo");
        var path = AlbumNotePath("Recibo");
        await File.WriteAllTextAsync(path, (await File.ReadAllTextAsync(path)).Replace("\n", "\r\n"));

        await AlbumPhoto(2, 0x02);

        var content = await File.ReadAllTextAsync(path);
        Assert.Equal(content.Count(c => c == '\n'), content.Count(c => c == '\r'));
        Assert.Contains("telegram_message_ids: [1, 2]\r\n", content);
        Assert.EndsWith("![[Anexos/2026-10-08 1432 - Recibo.jpg]]\r\n![[Anexos/2026-10-08 1432 - Recibo (2).jpg]]", content);
    }

    [Fact]
    public async Task Se_a_Nota_do_album_saiu_da_Inbox_a_proxima_foto_cria_uma_Nota_nova()
    {
        await AlbumPhoto(1, 0x01, "Recibo");
        var organized = Path.Combine(_vault, "Pessoal");
        Directory.CreateDirectory(organized);
        var moved = Path.Combine(organized, "Recibo.md");
        File.Move(AlbumNotePath("Recibo"), moved);
        var movedContent = await File.ReadAllTextAsync(moved);

        var second = await AlbumPhoto(2, 0x02);

        Assert.Equal(Resposta.Texto("✅ Nota criada"), second);
        Assert.Equal(movedContent, await File.ReadAllTextAsync(moved));
        Assert.Contains("telegram_message_id: 2\ntelegram_media_group_id: G1\ntelegram_message_ids: [2]\n", await File.ReadAllTextAsync(AlbumNotePath("Imagem")));
    }

    [Fact]
    public async Task Albuns_diferentes_viram_Notas_diferentes()
    {
        await AlbumPhoto(1, 0x01, "Primeiro", group: "G1");
        await AlbumPhoto(2, 0x02, "Segundo", group: "G10");
        await AlbumPhoto(3, 0x03, group: "G1");

        Assert.Equal(["2026-10-08 1432 - Primeiro.md", "2026-10-08 1432 - Segundo.md"], InboxFiles().Order(StringComparer.Ordinal).ToArray());
        Assert.Contains("telegram_message_ids: [1, 3]", await File.ReadAllTextAsync(AlbumNotePath("Primeiro")));
        Assert.Contains("telegram_message_ids: [2]", await File.ReadAllTextAsync(AlbumNotePath("Segundo")));
    }

    [Fact]
    public async Task Se_a_primeira_foto_falhou_a_segunda_cria_a_Nota_do_album()
    {
        _arquivos.Failure = (id, _) => id == "album-1" ? new HttpRequestException("rede caiu") : null;
        var first = await AlbumPhoto(1, 0x01, "Recibo");

        var second = await AlbumPhoto(2, 0x02);

        Assert.Equal(Resposta.Texto("❌ Erro ao salvar nota"), first);
        Assert.Equal(Resposta.Texto("✅ Nota criada"), second);
        Assert.Contains("telegram_message_id: 2\ntelegram_media_group_id: G1\ntelegram_message_ids: [2]\n", await File.ReadAllTextAsync(AlbumNotePath("Imagem")));
    }

    [Fact]
    public async Task Falha_ao_baixar_uma_foto_posterior_responde_erro_e_deixa_a_Nota_e_os_Anexos_como_estavam()
    {
        await AlbumPhoto(1, 0x01, "Recibo");
        var before = await File.ReadAllTextAsync(AlbumNotePath("Recibo"));
        _arquivos.Failure = (id, _) => id == "album-2" ? new HttpRequestException("rede caiu") : null;

        var second = await AlbumPhoto(2, 0x02);

        Assert.Equal(Resposta.Texto("❌ Erro ao salvar nota"), second);
        Assert.Equal(before, await File.ReadAllTextAsync(AlbumNotePath("Recibo")));
        Assert.Equal([$"{Stem}Recibo.jpg"], AnexoFiles());
    }

    [Fact]
    public async Task Foto_posterior_grande_demais_responde_o_aviso_e_deixa_tudo_como_estava()
    {
        await AlbumPhoto(1, 0x01, "Recibo");
        var before = await File.ReadAllTextAsync(AlbumNotePath("Recibo"));
        _arquivos.With("album-2", 0x02);

        var second = await _handler.HandleAsync(PhotoUpdate(null, 2, bigFileId: "album-2", mediaGroupId: "G1", bigFileSize: MaxImageBytes + 1), CancellationToken.None);

        Assert.Equal(Resposta.Texto("❌ Imagem grande demais (máximo 20 MB)"), second);
        Assert.Equal(before, await File.ReadAllTextAsync(AlbumNotePath("Recibo")));
    }

    [Fact]
    public async Task Com_a_Inbox_ilegivel_a_foto_posterior_responde_erro_sem_criar_outra_Nota_nem_baixar()
    {
        await AlbumPhoto(1, 0x01, "Recibo");
        var path = AlbumNotePath("Recibo");
        var before = await File.ReadAllTextAsync(path);

        Resposta second;
        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
            second = await AlbumPhoto(2, 0x02);

        Assert.Equal(Resposta.Texto("❌ Erro ao salvar nota"), second);
        Assert.Equal([$"{Stem}Recibo.jpg"], AnexoFiles());
        Assert.Equal(before, await File.ReadAllTextAsync(path));
        Assert.False(File.Exists(path + ".tmp"));
    }

    [Fact]
    public async Task Imagens_enviadas_como_arquivo_tambem_formam_um_album()
    {
        _arquivos.With("doc-a", 0x0A).With("doc-b", 0x0B);
        var first = DocumentUpdate("a.png", "image/png", "Capturas", messageId: 1);
        first.Message!.Document!.FileId = "doc-a";
        first.Message.MediaGroupId = "G1";
        var second = DocumentUpdate("b.png", "image/png", messageId: 2);
        second.Message!.Document!.FileId = "doc-b";
        second.Message.MediaGroupId = "G1";

        await _handler.HandleAsync(first, CancellationToken.None);
        var reply = await _handler.HandleAsync(second, CancellationToken.None);

        Assert.Equal(Resposta.Nenhuma, reply);
        Assert.EndsWith(
            $"![[Anexos/{Stem}Capturas.png]]\n![[Anexos/{Stem}Capturas (2).png]]",
            await File.ReadAllTextAsync(AlbumNotePath("Capturas")));
    }

    // ----- Formatos que o Obsidian escreve, ids que se parecem e nomes -----

    [Fact]
    public async Task Id_de_mensagem_que_e_prefixo_de_outro_na_lista_nao_e_confundido()
    {
        await AlbumPhoto(1, 0x01, "Recibo");
        await AlbumPhoto(12, 0x0C);

        var reply = await AlbumPhoto(2, 0x02); // "2" aparece dentro de "12", mas a mensagem 2 ainda não foi guardada

        Assert.Equal(Resposta.Nenhuma, reply);
        Assert.Contains("telegram_message_ids: [1, 12, 2]", await File.ReadAllTextAsync(AlbumNotePath("Recibo")));
        Assert.Equal(3, AnexoFiles().Length);
    }

    [Fact]
    public async Task Listas_em_bloco_que_o_Obsidian_escreve_ao_editar_propriedades_sao_lidas_e_reescritas_sem_perder_nada()
    {
        await AlbumPhoto(1, 0x01, "#trabalho");
        var path = AlbumNotePath("Imagem");
        var inObsidianStyle = (await File.ReadAllTextAsync(path))
            .Replace("telegram_message_ids: [1]\n", "telegram_message_ids:\n  - 1\n")
            .Replace("tags: [trabalho]\n", "tags:\n  - trabalho\n")
            .Replace("categorias: [\"[[Trabalho]]\"]\n", "categorias:\n  - \"[[Trabalho]]\"\n");
        await File.WriteAllTextAsync(path, inObsidianStyle);

        await AlbumPhoto(2, 0x02, "#financas");

        var content = await File.ReadAllTextAsync(path);
        Assert.Contains("\ntelegram_message_ids: [1, 2]\n", content);
        Assert.Contains("\ntags: [trabalho, financas]\n", content);
        Assert.Contains("\ncategorias: [\"[[Trabalho]]\", \"[[Financas]]\"]\n", content);
        Assert.DoesNotContain("\n  - ", content); // nenhuma linha do bloco antigo ficou solta
        Assert.Equal(Resposta.Nenhuma, await AlbumPhoto(2, 0x02)); // e a foto 2 reprocessada é reconhecida na lista nova
    }

    [Fact]
    public async Task Foto_do_meio_reprocessada_e_reconhecida_mesmo_com_a_lista_de_ids_em_bloco()
    {
        await AlbumPhoto(1, 0x01, "Recibo");
        await AlbumPhoto(2, 0x02);
        var path = AlbumNotePath("Recibo");
        await File.WriteAllTextAsync(path, (await File.ReadAllTextAsync(path)).Replace("telegram_message_ids: [1, 2]\n", "telegram_message_ids:\n  - 1\n  - 2\n"));
        var downloads = _arquivos.Downloads.Count;

        var again = await AlbumPhoto(2, 0x02);

        Assert.Equal(Resposta.Nenhuma, again);
        Assert.Equal(downloads, _arquivos.Downloads.Count);
    }

    [Fact]
    public async Task Tags_entre_aspas_simples_ou_escalares_nao_sao_duplicadas()
    {
        await AlbumPhoto(1, 0x01, "#financas");
        var path = AlbumNotePath("Imagem");
        await File.WriteAllTextAsync(path, (await File.ReadAllTextAsync(path)).Replace("tags: [financas]\n", "tags: 'financas'\n"));

        await AlbumPhoto(2, 0x02, "#financas #trabalho");

        var content = await File.ReadAllTextAsync(path);
        Assert.Contains("\ntags: ['financas', trabalho]\n", content);
        Assert.Contains("\ncategorias: [\"[[Financas]]\", \"[[Trabalho]]\"]\n", content);
    }

    [Fact]
    public async Task Nota_com_sufixo_de_nome_ocupado_nao_acumula_sufixo_nos_Anexos()
    {
        Directory.CreateDirectory(Inbox);
        await File.WriteAllTextAsync(AlbumNotePath("Recibo"), "uma Nota minha"); // faz a Nota do álbum se chamar "Recibo (2).md"

        await AlbumPhoto(1, 0x01, "Recibo");
        await AlbumPhoto(2, 0x02);
        await AlbumPhoto(3, 0x03);

        // Sem tirar o " (2)" do nome da Nota, a terceira foto viraria "Recibo (2) (2).jpg".
        Assert.Equal([$"{Stem}Recibo (2).jpg", $"{Stem}Recibo (3).jpg", $"{Stem}Recibo.jpg"], AnexoFiles());
        Assert.EndsWith(
            $"![[Anexos/{Stem}Recibo.jpg]]\n![[Anexos/{Stem}Recibo (2).jpg]]\n![[Anexos/{Stem}Recibo (3).jpg]]",
            await File.ReadAllTextAsync(AlbumNotePath("Recibo (2)")));
    }

    [Fact]
    public async Task Legenda_posterior_sem_nenhuma_imagem_do_Marvim_no_corpo_vai_para_o_fim_separada_do_link()
    {
        await AlbumPhoto(1, 0x01);
        var path = AlbumNotePath("Imagem");
        await File.WriteAllTextAsync(path, (await File.ReadAllTextAsync(path)).Replace("![[Anexos/2026-10-08 1432 - Imagem.jpg]]", "meu texto"));

        await AlbumPhoto(2, 0x02, "Recibo");

        Assert.EndsWith("\n\nmeu texto\n\nRecibo\n\n![[Anexos/2026-10-08 1432 - Imagem (2).jpg]]", await File.ReadAllTextAsync(path));
    }

    [Fact]
    public async Task Legenda_so_com_espacos_nao_acrescenta_nada_alem_do_link()
    {
        await AlbumPhoto(1, 0x01, "Recibo");

        await AlbumPhoto(2, 0x02, "   ");

        Assert.EndsWith("Recibo\n\n![[Anexos/2026-10-08 1432 - Recibo.jpg]]\n![[Anexos/2026-10-08 1432 - Recibo (2).jpg]]", await File.ReadAllTextAsync(AlbumNotePath("Recibo")));
    }

    [Fact]
    public async Task Legenda_posterior_numa_Nota_com_quebras_de_linha_do_Windows_mantem_todas_no_padrao_do_Windows()
    {
        await AlbumPhoto(1, 0x01);
        var path = AlbumNotePath("Imagem");
        await File.WriteAllTextAsync(path, (await File.ReadAllTextAsync(path)).Replace("\n", "\r\n"));

        await AlbumPhoto(2, 0x02, "Recibo\ncom duas linhas #financas");

        var content = await File.ReadAllTextAsync(path);
        Assert.Equal(content.Count(c => c == '\n'), content.Count(c => c == '\r'));
        Assert.Contains("\r\n\r\nRecibo\r\ncom duas linhas #financas\r\n\r\n![[Anexos/", content);
    }

    // ----- Falhas ao atualizar a Nota -----

    [Fact]
    public async Task Trava_passageira_na_Nota_depois_do_download_e_tentada_de_novo_e_a_imagem_entra()
    {
        await AlbumPhoto(1, 0x01, "Recibo");
        var path = AlbumNotePath("Recibo");
        var handler = NewHandler(TimeSpan.FromMilliseconds(250));
        _arquivos.With("album-2", 0x02);
        // O Obsidian (ou um antivírus) pega o arquivo logo depois do download e o solta em instantes.
        _arquivos.AfterDownload = fileId =>
        {
            var held = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);
            _ = Task.Run(async () =>
            {
                await Task.Delay(60);
                held.Dispose();
            });
        };

        var reply = await handler.HandleAsync(PhotoUpdate(null, 2, bigFileId: "album-2", mediaGroupId: "G1"), CancellationToken.None);

        Assert.Equal(Resposta.Nenhuma, reply);
        Assert.Equal(2, AnexoFiles().Length);
        Assert.Contains("telegram_message_ids: [1, 2]", await File.ReadAllTextAsync(path));
    }

    [Fact]
    public async Task Nota_travada_para_sempre_depois_do_download_responde_erro_apaga_o_Anexo_novo_e_nao_deixa_lixo()
    {
        await AlbumPhoto(1, 0x01, "Recibo");
        var path = AlbumNotePath("Recibo");
        var before = await File.ReadAllTextAsync(path);
        FileStream? held = null;
        _arquivos.AfterDownload = _ => held = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);

        Resposta second;
        try
        {
            second = await AlbumPhoto(2, 0x02);
        }
        finally
        {
            held?.Dispose();
        }

        Assert.Equal(Resposta.Texto("❌ Erro ao salvar nota"), second);
        Assert.Equal([$"{Stem}Recibo.jpg"], AnexoFiles());
        Assert.Equal(before, await File.ReadAllTextAsync(path));
        Assert.False(File.Exists(path + ".tmp"));
    }

    [Fact]
    public async Task Desligar_depois_do_download_de_uma_foto_posterior_apaga_o_Anexo_e_deixa_a_excecao_passar()
    {
        await AlbumPhoto(1, 0x01, "Recibo");
        var before = await File.ReadAllTextAsync(AlbumNotePath("Recibo"));
        using var shutdown = new CancellationTokenSource();
        _arquivos.With("album-2", 0x02);
        _arquivos.AfterDownload = _ => shutdown.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _handler.HandleAsync(PhotoUpdate(null, 2, bigFileId: "album-2", mediaGroupId: "G1"), shutdown.Token));

        Assert.Equal([$"{Stem}Recibo.jpg"], AnexoFiles());
        Assert.Equal(before, await File.ReadAllTextAsync(AlbumNotePath("Recibo")));
    }

    [Fact]
    public async Task Nota_de_album_com_o_frontmatter_estragado_responde_erro_sem_mexer_no_que_o_usuario_tem()
    {
        await AlbumPhoto(1, 0x01, "Recibo");
        var path = AlbumNotePath("Recibo");
        var broken = (await File.ReadAllTextAsync(path)).Replace("\n---\n\nRecibo", "\n\nRecibo"); // o frontmatter nunca fecha
        await File.WriteAllTextAsync(path, broken);

        var second = await AlbumPhoto(2, 0x02);

        Assert.Equal(Resposta.Texto("❌ Erro ao salvar nota"), second);
        Assert.Equal(broken, await File.ReadAllTextAsync(path));
        Assert.Equal([$"{Stem}Recibo.jpg"], AnexoFiles());
    }

    [Fact]
    public async Task Foto_sozinha_nao_ganha_campos_de_album()
    {
        await SendPhoto("Recibo");

        var content = await File.ReadAllTextAsync(AssertNoteExists($"{Stem}Recibo.md"));
        Assert.DoesNotContain("telegram_media_group_id", content);
        Assert.DoesNotContain("telegram_message_ids", content);
    }
}
