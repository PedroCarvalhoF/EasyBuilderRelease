# EasyPRO 2026-12-17

Os ZIPs e APKs estão disponíveis para download direto na seção **Assets** da [release EasyPRO de 17/12/2026](https://github.com/PedroCarvalhoF/EasyBuilderRelease/releases/tag/easypro-2026-12-17).

A fila do EasyBuilderRelease publicou os 12 alvos em configuração Release e terminou em 17/12/2026 às 09h13 (horário de Brasília). Todos os alvos retornaram código de saída zero.

| Alvo | Pacote | Bytes |
| --- | --- | ---: |
| API | EasyLoginBase.zip | 184609386 |
| Blazor WebApp | EasyLoginBase.WebAppBlazor2.zip | 9763645 |
| BeeOn Manager Blazor | EasyManager.BeeonManagerBlazor.zip | 3401324 |
| Servidor Impressao | EasyManagerServidorImpressoras.zip | 56020247 |
| BeeOn Manager Blazor Release | EasyManager.BeeonManagerBlazor.Release.zip | 590746 |
| EasyIAGestor | EasyIAGestor.zip | 50318119 |
| BeeOn Manager Blazor Monitoramento | EasyManager.BeeonManagerBlazor.Monitoramento.zip | 536627 |
| API Asaas | EasyManager.Integrations.Asaas.Api.zip | 4318390 |
| API InfinitePay | EasyManager.Integrations.InfinitePay.Api.zip | 2886886 |
| API Mercado Pago | EasyManager.Integrations.MercadoPago.Api.zip | 4616006 |
| MAUI Android | com.companyname.easymanagerapp-Signed.apk | 203144234 |
| MAUI Windows | EasyManagerApp-Windows.zip | 139330860 |

Os pacotes usam Git LFS. Após selecionar a branch **releases/2026-12-17**, execute o comando abaixo para baixar os binários deste lote.

    git lfs pull --include="COMERCIO_FACIL_RELEASE_2026-12-17_085151/**"

Os hashes SHA-256 estão em **SHA256SUMS.txt**.

Os ZIPs seguem os manifestos de publicação da execução, incluindo os recursos estáticos dos projetos web e o script do servidor de impressão. O APK teve a assinatura v2/v3 validada com o certificado Android Debug.

Configure as strings de conexão e credenciais pelo ambiente de implantação conforme os serviços habilitados. Para a API EasyLoginBase, configure também OfflineAuth__RsaKeyFilePath se usar assinatura offline.
