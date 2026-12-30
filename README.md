# PadLink · Glifo Works

Monitor e laboratório de controles para Windows 10 e 11 x64. Versão 1.0.0.

![Abertura](docs/Abertura.png)

![Painel com dados simulados](docs/Painel.png)

## Como usar

Instale pelo executável de instalação ou abra a pasta portátil extraída. O aplicativo requer .NET Framework 4.8. Selecione o controle para testar os botões, sinais dos analógicos, gatilhos, drift, circularidade, zona morta simulada, vibração e luz RGB. O controle e o driver determinam os recursos disponíveis.

![Teste com dados simulados](docs/Teste_PS4.png)

As opções de cor aparecem nos perfis HID de PS4 compatíveis (054C:05C4 e 054C:09CC) e em entradas com LED ajustável informado pela SDL. O PadLink oculta essas opções nos controles Microsoft Xbox. Trocar o desenho não altera o suporte. Para selecionar entre dispositivos idênticos, use Entrada SDL. Alguns genéricos imitam os IDs do PS4 e podem ignorar os comandos.

![Xbox Series simulado sem opções de iluminação](docs/Teste_XInput.png)

Em **Definir original**, escolha a referência da iluminação. A última cor aceita pelo driver é reaplicada ao reabrir e reconectar. A cor de fábrica não é lida automaticamente.

Use o botão de avisos no topo do painel para ativar ou silenciar as notificações. Minimize para a bandeja e desligue o controle para conferir a detecção. Alguns receptores continuam ativos mesmo com o controle desligado. Consulte o [guia](LEIA-ME.txt) para interpretar os resultados e conhecer as limitações.

## Compilação no Windows

Com Windows x64, .NET Framework 4.8, PowerShell e NSIS 3 instalado na pasta padrão, abra um terminal na raiz do projeto e execute

```powershell
.\build.ps1 -Test -Installer
```

O script baixa e verifica a SDL2 oficial se ela ainda não estiver presente. Omitir -Installer dispensa NSIS. A opção -Test usa dados simulados e joysticks virtuais. O fluxo de CI compila e testa sem criar uma publicação.

## Estado da versão

Confira o [roteiro de validação](docs/VALIDACAO.md). O projeto não inclui assinatura de código. Os arquivos de terceiros mantêm suas licenças em [SDL](LICENSE-SDL2.txt) e [GameControllerDB](LICENSE-DB.txt). A base foi filtrada para Windows. A licença de distribuição do código próprio ainda está em aberto. O Glifo é a identidade visual do projeto.
