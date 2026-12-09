# EasyBuilderRelease

A aba **Releases** abre com a lista fixa à esquerda. **Gerar releases** publica cada item da lista na ordem exibida:

1. `EasyLoginBase`
2. `EasyLoginBase.WebAppBlazor2`
3. `EasyManager.BeeonManagerBlazor`
4. `EasyManagerServidorImpressoras`

Use **Remover selecionado**, a tecla **Delete** ou o menu de contexto para retirar um item. A seleção da fila é salva entre sessões. **Restaurar lista** recoloca os quatro itens na ordem original.

As publicações usam a pasta fixa `COMERCIO_FACIL_RELEASE` ao lado da solução do EasyBuilderRelease. A entrada do servidor de impressão é `EasyManagerServidorImpressoras.slnx`. A solução identifica o projeto principal de mesmo nome, publicado como autocontido para `win-x64`.

```text
COMERCIO_FACIL_RELEASE/
  EasyLoginBase/
  EasyLoginBase.WebAppBlazor2/
  EasyManager.BeeonManagerBlazor/
  EasyManagerServidorImpressoras/
  logs/<execucao>/
    api.log
    blazor-webapp.log
    beeon-manager-blazor.log
    servidor-impressao.log
    status-release.json
    manifesto-release.txt
  status-release.json
  manifesto-release.txt
```

As pastas de saída são reutilizadas. Arquivos e releases anteriores permanecem no local. O `dotnet publish` atualiza os arquivos gerados que têm o mesmo nome.

O log da tela agrupa as mensagens de toda a fila em uma única caixa de texto, com até 120 mil caracteres recentes. Cada publicação grava o log completo em arquivo. A pasta de cada execução recebe também seu manifesto e seu status. O manifesto e o status da raiz representam a última execução.

O limite de duração é configurável de 1 a 1440 minutos por publicação, com padrão de 60. A tela mostra o andamento, o PID ativo e o horário da última saída. O arquivo `status-release.json` é atualizado aproximadamente a cada 5 segundos e ao terminar. Uma execução anterior sem encerramento registrado é sinalizada na tela.

Com a API na fila, uma falha nela bloqueia os dois Blazor e a fila segue para o servidor de impressão. Se a API tiver sido removida da lista, os Blazor selecionados são publicados normalmente. **Cancelar** encerra a publicação ativa e impede o início dos itens pendentes. Se o processo permanecer ativo após uma tentativa de encerramento, a fila é interrompida e o PID fica registrado para conferência.

A aba **Git** continua disponível para consultar o histórico. A publicação de releases e as operações Git são acionadas separadamente.

Compilar o aplicativo

```powershell
dotnet build EasyBuilderRelease.slnx -c Release
```

Executar as verificações de regressão

```powershell
dotnet run --project EasyBuilderRelease.Checks/EasyBuilderRelease.Checks.csproj -c Release
```

As verificações usam um publicador simulado e cobrem a ordem, remoção e restauração dos itens, reaproveitamento de pastas, logs, resolução da solução de impressão, timeout, cancelamento e continuidade da fila. As evidências e a imagem da tela são gravadas em `EasyBuilderRelease.Checks/artifacts`.

[Análise de desempenho](DESEMPENHO.md)
