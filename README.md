# EasyBuilderRelease

As publicações usam a pasta fixa `COMERCIO_FACIL_RELEASE`, ao lado da solução. Cada projeto recebe uma subpasta com o nome do `.csproj`. O mesmo projeto MAUI usa `Android` e `Windows` para separar os artefatos das duas plataformas.

```text
COMERCIO_FACIL_RELEASE/
  EasyManagerApp/
    Android/
    Windows/
  EasyLoginBase/
  EasyLoginBase.WebAppBlazor/
  EasyManagerServidorImpressoras/
  EasyModuloPontoVendaDesktop/
  logs/<execucao>/
    <tipo>.log
    status-release.json
    manifesto-release.txt
  status-release.json
  manifesto-release.txt
```

Os nomes acompanham o projeto selecionado; os nomes acima representam os projetos locais atuais. As pastas de saída são reutilizadas. O aplicativo não exclui pastas antigas, arquivos auxiliares ou saídas Android. O `dotnet publish` atualiza os arquivos gerados com o mesmo nome; arquivos antigos que deixarem de fazer parte da publicação podem permanecer na saída.

Cada execução mantém logs e manifesto próprios. O manifesto na raiz descreve a execução mais recente, incluindo falhas e bloqueios. As saídas dos projetos que não participam da execução permanecem no local.

O fluxo de release não executa `git add`, `git commit` ou `git push`. A aba Git continua disponível e carrega o histórico quando aberta. A dependência existente de publicar a API antes do Blazor foi mantida.

Para deixar uma release executando, ajuste os limites antes de iniciar: MAUI tem padrão de **180 minutos por projeto** e os demais, **60 minutos por projeto**, configuráveis de 1 a 1440 minutos. Os limites escolhidos são salvos com os projetos. Esses limites são de duração total do publish, incluindo etapas que continuam emitindo mensagens; aumente o valor se o projeto normalmente exigir mais tempo.

A tela mostra quantos projetos terminaram, tempo decorrido, projetos ativos, PID e horário da última saída. A cada 5 segundos o log registra uma verificação. Após 5 minutos sem saída do build, aparece um aviso; esse silêncio não encerra a publicação nem prova travamento. As mensagens do acompanhamento não atualizam o horário da última saída do build.

O arquivo `COMERCIO_FACIL_RELEASE/status-release.json` é atualizado aproximadamente a cada 5 segundos e ao terminar. Ele contém o estado da execução, horários, códigos de saída, limites e diretório dos logs. Uma cópia permanece na pasta de cada execução. Ao voltar, confira o estado final ou se `UpdatedAt` continua recente. Um horário parado indica que o acompanhamento deixou de atualizar; a existência do arquivo, sozinha, não comprova progresso do build. Ao reabrir o aplicativo, uma execução sem encerramento registrado é sinalizada para conferência.

Erros do publish e timeouts são registrados, e os próximos projetos independentes seguem na fila. Se a API falhar ou atingir o limite, o Blazor é bloqueado. No timeout, o aplicativo tenta encerrar o publish e sua árvore de processos. Se o encerramento falhar, interrompe a fila e registra o PID para conferência. O botão **Cancelar release** encerra as publicações ativas e impede iniciar as pendentes. Fechar a janela durante a execução orienta a cancelar primeiro, sem abrir uma confirmação que deixe a release esperando.

O computador precisa permanecer ligado e sem suspensão. O acompanhamento não retoma automaticamente uma execução interrompida pelo encerramento do aplicativo, reinício ou desligamento do Windows. Uma janela aberta antes da recompilação continua usando a versão anterior até ser reiniciada.

Compilar o aplicativo:

```powershell
dotnet build EasyBuilderRelease.slnx -c Release
```

Executar as verificações de regressão:

```powershell
dotnet run --project EasyBuilderRelease.Checks/EasyBuilderRelease.Checks.csproj -c Release
```

As verificações usam um publicador simulado, sem publicar os projetos de produção nem acessar Git. Exercitam preservação de arquivos e pastas, repetição de publicação, saída por plataforma, logs completos, limite do log na tela, código de falha, cópia do script de impressão, MAUI silencioso e demorado, timeout com processo filho, cancelamento, persistência do acompanhamento, continuidade da fila e bloqueio do Blazor. As evidências e uma imagem da tela ficam em `EasyBuilderRelease.Checks/artifacts`, sem limpeza automática.

A análise de desempenho está em [DESEMPENHO.md](DESEMPENHO.md).
