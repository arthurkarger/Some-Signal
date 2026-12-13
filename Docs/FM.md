# Rádio de campanha

O RX-47 está na bancada do escritório. Aproxime-se e pressione **E** ou toque na mão branca. O primeiro botão liga o aparelho e o segundo controla o volume. Arraste o botão maior na horizontal ou na vertical para sintonizar. A roda do mouse faz ajustes de 0,1 MHz. Para voltar, use **E**, **Esc**, o botão direito ou a seta. O aparelho pode continuar tocando enquanto você anda.

## Campanha e persistência

A primeira abertura cria uma campanha local. O projeto tem uma campanha ativa por instalação. Reiniciar a cena, reabrir o aplicativo, recriar o jogador e desligar o rádio preservam a distribuição. O jogo ainda não tem fluxo de morte nem tela de nova campanha. A integração futura deverá chamar `ReceiverSound.BeginNewCampaign()` uma vez ao confirmar uma campanha nova. Um respawn deve manter o save ativo.

O arquivo `radio-campaign.json` em `Application.persistentDataPath` contém a versão, a seed de 128 bits e os dados de cada estação por ID. `hundredKHz` armazena a posição inteira do canal em unidades de 100 kHz. A exposição é registrada em segundos. O arquivo `.bak` mantém uma segunda cópia. A geração é salva imediatamente. A exposição pendente é gravada a cada 20 segundos de uso com alterações, ao terminar o áudio, na pausa, na perda de foco, na desativação do receptor e ao sair. Uma interrupção abrupta pode perder a exposição posterior ao último salvamento.

A restauração usa as frequências gravadas e aceita a reordenação do catálogo. IDs alterados, catálogos de tamanho diferente e faixas incompatíveis requerem migração explícita. Se ambas as cópias estiverem ilegíveis, o receptor registra um erro e opera em memória, preservando os arquivos para recuperação.

## Catálogo

[Stations.json](../Assets/FM/Stations.json) define os quatro programas existentes. Os tipos Common, Narrative, Secret e Cursed são apenas classificações. Os quatro estão acessíveis. Não há efeitos associados à categoria.

Cada centro fica na grade de 0,1 MHz. O gerador ordena os IDs, embaralha as estações com a seed, reserva toda a largura de recepção de cada uma e reparte o espaço livre entre elas e as extremidades. O sinal inteiro cabe na faixa de 87,5 a 108,0 MHz. A distância mínima entre bordas é 0,1 MHz. Uma configuração impossível falha na geração da cena.

- `tolerance` define a faixa de recepção plena de cada lado do centro. O padrão é 0,05 MHz.
- `halfWidth` define a distância até o sinal zerar. A intensidade cai suavemente até a borda e controla a música, o filtro de áudio, a estática e a interferência.
- `condition` é uma chave opcional. Uma chave preenchida requer uma resposta positiva de `Campaign.ConditionMet`. Sem chave, a estação é livre.
- `Campaign.LockChanged` informa o ID e a aquisição ou perda da sintonia. Os limiares de entrada e saída são 78% e 54% para evitar notificações repetidas perto do limite. Nenhum evento tem consequências no jogo.
- `Campaign.Exposure(i)` acumula o tempo ativo ponderado pela intensidade. Dois segundos com 50% de sinal equivalem a um segundo de exposição. O contador para ao desligar, zerar o volume, pausar ou perder o foco.

## Validação na Unity

Abra **Some Signal → Monitor FM**. Em Play Mode, a janela permite observar a campanha e sintonizar uma estação no aparelho real. A simulação isolada aceita uma seed de teste e permite varrer o dial sem gravar no save. A opção **Sortear** preenche uma nova seed e **Gerar mapa** aplica o valor. A ferramenta vive em `Assets/Editor` e não entra no executável.

**Some Signal → Check analogue receiver** executa os testes do gerador e do armazenamento em uma pasta temporária antes de repetir os gestos do mouse e do toque. O fluxo Android chama essa mesma verificação. Para reconstruir o catálogo após editar o JSON, use **Some Signal → Generate corridor**.
