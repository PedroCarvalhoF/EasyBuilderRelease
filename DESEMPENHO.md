# Desempenho do EasyBuilderRelease

Análise do código em 11/11/2026. Os pontos abaixo tratam do orquestrador de releases. Não foi feito benchmark das aplicações publicadas nem uma publicação completa de produção; portanto, não há percentual de ganho medido.

| Ponto encontrado | Alteração aplicada | Efeito esperado |
| --- | --- | --- |
| Cada linha de stdout/stderr executava `Flush` no arquivo. | Escrita com buffer e `Flush` quando uma nova linha chega após um segundo, além do fechamento do arquivo. | Reduzir operações de escrita por linha. O arquivo completo continua disponível ao concluir a execução. |
| Cada linha agendava uma atualização na thread da interface, com dois `AppendText` e rolagem. | Agrupamento em uma caixa de texto a cada 100 ms, com uma operação `AppendText` e uma rolagem por lote. | Reduzir trabalho da interface durante builds com muitos logs. |
| Os controles acumulavam todo o log sem limite. | Limite de 120 mil caracteres recentes na caixa de texto e no lote pendente. | Limitar memória e custo de renderização. Os arquivos mantêm o log completo. |
| O histórico Git era consultado ao abrir o aplicativo. | Consulta ao abrir a aba Git. | Retirar processos Git do carregamento inicial da tela de releases. |
| Toda saída Android era enumerada e arquivos/pastas eram excluídos após o publish. | Consulta apenas aos APKs, preservando o conteúdo da saída. | Reduzir operações de disco e cumprir a preservação das pastas. |
| Toda release bem-sucedida executava add, commit e push. | Etapa removida. | Eliminar o custo de indexação de binários, criação de commit e comunicação com o remoto. |

Os logs e o manifesto agora registram a duração de cada item, incluindo o processo de publicação e suas etapas posteriores. Isso permite comparar execuções futuras usando os mesmos projetos e condições.

A fila atual inicia uma publicação por vez. Cada invocação ainda usa os workers do MSBuild com `/m`. [Referência Microsoft](https://learn.microsoft.com/en-us/visualstudio/msbuild/building-multiple-projects-in-parallel-with-msbuild).

Próximas melhorias a avaliar

1. **Comparar a verbosidade `normal` com `minimal`.** O comando atual continua usando `normal` para preservar o diagnóstico existente. Avaliar a redução do volume de mensagens em uma publicação real, mantendo erros e avisos necessários.
2. **Medir etapas antes de usar `--no-restore` ou `--no-build`.** Essas opções exigem uma restauração ou compilação válida para o mesmo framework, runtime e propriedades.

O agrupamento de logs foi motivado pelas chamadas observadas no código. A documentação confirma que [`Flush`](https://learn.microsoft.com/en-us/dotnet/api/system.io.streamwriter.flush?view=net-9.0) esvazia o buffer no stream e que [`BeginInvoke`](https://learn.microsoft.com/en-us/dotnet/api/system.windows.forms.control.begininvoke?view=windowsdesktop-9.0) agenda trabalho na thread do controle. O ganho concreto depende do volume de logs e do hardware.
