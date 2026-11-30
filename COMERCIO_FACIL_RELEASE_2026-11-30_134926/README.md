# EasyPRO 2026-11-30

Os oito alvos foram publicados em configuração Release com a skill easymanager-release. Os pacotes incluem um APK assinado para Android e sete arquivos ZIP. O certificado do APK foi validado com a chave Android Debug configurada no ambiente.

| Alvo | Pacote | Bytes |
| --- | --- | ---: |
| EasyLoginBase | EasyLoginBase.zip | 240509576 |
| EasyLoginBase.WebAppBlazor | EasyLoginBase.WebAppBlazor.zip | 10494251 |
| EasyLoginBase.WebAppBlazor2 | EasyLoginBase.WebAppBlazor2.zip | 9385850 |
| EasyManagerApp-Android | com.companyname.easymanagerapp-Signed.apk | 160623081 |
| EasyManagerApp-Windows | EasyManagerApp-Windows.zip | 148336507 |
| EasyManagerApp.WindowsForms.Net | EasyManagerApp.WindowsForms.Net.zip | 122947544 |
| EasyManagerServidorImpressoras | EasyManagerServidorImpressoras.zip | 70541836 |
| EasyModuloPontoVendaDesktop | EasyModuloPontoVendaDesktop.zip | 94020973 |

Os pacotes usam Git LFS. Execute git lfs pull no checkout da branch para baixar os binários. Os hashes SHA-256 estão em SHA256SUMS.txt.

## Configuração da API

Forneça as strings de conexão, a chave JWT, as credenciais de e-mail e a configuração de assinatura offline pelo ambiente de implantação. Preencha ConnectionStrings__, JwtOptions__SecurityKey, EmailSettings__Username, EmailSettings__Password, OfflineAuth__RsaKeyFilePath e TelegramBot__BotToken conforme os serviços habilitados.

## Revisões locais durante a publicação

| Repositório | Revisão | Alterações locais |
| --- | --- | --- |
| EasyLoginBase | 9d9f5e2d2f59fb4646f91ebedf4d24feb59254dd | não |
| EasyManagerApp | c04bfa5394572a8ca792d8ed7286544ec64a0679 | sim |
| EasyManagerApp.WindowsForms.Net | d80740bbba810c020381142b103ac3c47970d28c | não |
| EasyManagerServidorImpressoras | d230931c320712c0ec43ac1afd2fd8a981e99153 | não |
| EasyModuloPontoVendaDesktop | 73b6ace2bb5fd9c326a6f6c21302f39db3fe6951 | sim |
