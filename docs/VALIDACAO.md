# Validação do PadLink 1.0.1

A compilação local usou Mono com as referências do .NET Framework 4.8 e NSIS. A interface foi renderizada com dados simulados. O teste virtual cobriu comandos SDL, RGB e vibração. A ação de CI ainda precisa rodar em um ambiente Windows.

## Antes da publicação

- [ ] Definir a licença do código e as permissões de uso da marca. Manter as duas licenças de terceiros.
- [ ] Rodar build.ps1 -Test -Installer em Windows x64 e conferir o resultado da CI.
- [ ] Instalar sem elevação, verificar atalhos, bandeja, início opcional e desinstalação.
- [ ] Conferir reconhecimento simultâneo de dois controles sem usar o nome comercial como prova do modelo.
- [ ] Conferir avisos de conexão, desconexão e bateria baixa. Desativar avisos, fechar e reabrir. Reativar.
- [ ] Validar RGB em controle compatível e conferir recusa em dispositivo sem LED programável. Repetir com cabo e Bluetooth.
- [ ] Verificar pausa do motor, drift e perda de sinal. Conferir encerramento sem processos residuais.
- [ ] Revisar artefatos, verificar assinaturas e gerar somas de verificação antes de decidir pela publicação.

- [ ] Validar a abertura normal e o início direto na bandeja.
- [ ] Conferir a leitura automática de bateria ao ligar e reconectar o PS4. Conferir RGB pelo caminho direto e com Shift, sem outros programas controlando o LED.

- [ ] Verificar referência original e cor ativa em duas execuções e durante vibração com o PS4 físico.
- [ ] Maximizar e restaurar a janela e conferir os cliques em escalas diferentes.
