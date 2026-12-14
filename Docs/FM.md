# Rádio de campanha

O RX-47 está na bancada do escritório. Aproxime-se e pressione **E** ou toque na mão branca. O primeiro botão liga o aparelho e o segundo controla o volume. Arraste o botão maior na horizontal ou na vertical para sintonizar. A roda do mouse faz ajustes de 0,1 MHz. Para voltar, use **E**, **Esc**, o botão direito ou a seta. O aparelho pode continuar tocando enquanto você anda.

## Campanha e persistência

A primeira abertura cria uma campanha local. O projeto tem uma campanha ativa por instalação. Reiniciar a cena, reabrir o aplicativo, recriar o jogador e desligar o rádio preservam a distribuição. O jogo ainda não tem fluxo de morte nem tela de nova campanha. A integração futura deverá chamar `ReceiverSound.BeginNewCampaign()` uma vez ao confirmar uma campanha nova. Um respawn deve manter o save ativo.

O arquivo `radio-campaign.json` em `Application.persistentDataPath` contém a versão, a seed de 128 bits e os dados de cada estação por ID. `hundredKHz` armazena a posição inteira do canal em unidades de 100 kHz. A exposição é registrada em segundos. O arquivo `.bak` mantém uma segunda cópia. A geração é salva imediatamente. A exposição pendente é gravada a cada 20 segundos de uso com alterações, ao desligar o aparelho, na pausa, na perda de foco, na desativação do receptor e ao sair. Uma interrupção abrupta pode perder a exposição posterior ao último salvamento.

A restauração usa as frequências gravadas e aceita a reordenação do catálogo. IDs alterados, catálogos de tamanho diferente e faixas incompatíveis requerem migração explícita. Se ambas as cópias estiverem ilegíveis, o receptor registra um erro e opera em memória, preservando os arquivos para recuperação.

## Catálogo

[Stations.json](../Assets/FM/Stations.json) define quatro programas com áudio e o canal reservado `canvas`. Os tipos Common, Narrative, Secret e Cursed são apenas classificações. Todos estão acessíveis. Não há efeitos associados à categoria.

Cada centro fica na grade de 0,1 MHz. O gerador ordena os IDs, embaralha as estações com a seed, reserva toda a largura de recepção de cada uma e reparte o espaço livre entre elas e as extremidades. O sinal inteiro cabe na faixa de 87,5 a 108,0 MHz. A distância mínima entre bordas é 0,1 MHz. Uma configuração impossível falha na geração da cena.

- `tolerance` define a faixa de recepção plena de cada lado do centro. O padrão é 0,05 MHz.
- `halfWidth` define a distância até o sinal zerar. A intensidade cai suavemente até a borda e controla a música, o filtro de áudio, a estática e a interferência.
- `condition` é uma chave opcional. Uma chave preenchida requer uma resposta positiva de `Campaign.ConditionMet`. Sem chave, a estação é livre.
- `Campaign.LockChanged` informa o ID e a aquisição ou perda da sintonia. Os limiares de entrada e saída são 78% e 54% para evitar notificações repetidas perto do limite.
- `Campaign.Exposure(i)` acumula o tempo ativo ponderado pela intensidade. Dois segundos com 50% de sinal equivalem a um segundo de exposição. O contador para ao desligar, zerar o volume, pausar ou perder o foco.

## Validação na Unity

Abra **Some Signal → Monitor FM**. Em Play Mode, a janela permite observar a campanha e sintonizar uma estação no aparelho real. A simulação isolada aceita uma seed de teste e permite varrer o dial sem gravar no save. A opção **Sortear** preenche uma nova seed e **Gerar mapa** aplica o valor. A ferramenta vive em `Assets/Editor` e não entra no executável.

**Some Signal → Check analogue receiver** executa os testes do gerador e do armazenamento em uma pasta temporária antes de repetir os gestos do mouse e do toque. O fluxo Android chama essa mesma verificação. Para reconstruir o catálogo após editar o JSON, use **Some Signal → Generate corridor**.


## Integração da primeira pista

O receptor aceita os arquivos abaixo em OGG ou WAV, com o mesmo nome base. Inclua apenas uma versão de cada um em `Assets/Resources/Audio`. As referências são resolvidas pelo Unity e a próxima build já inclui os arquivos. Eles podem ser adicionados independentemente.

| Nome base | Reprodução |
| --- | --- |
| `CanvasSong` | Programa FM espacial no mixer do RX-47, em loop, com o controle de volume e a curva de sintonia existentes |
| `CanvasProgress` | Uma vez na transição, com ganho 0,32, a partir do alto-falante, sem o pitch do interruptor |

Na ausência da música, a estática se atenua até o silêncio. A lógica permite testar a sequência inteira. Sem o efeito, não ocorre reprodução na transição. `FrameImpact` é o som mecânico do contato com o piso.

A versão 2 mantém as quatro frequências e exposições da versão 1 e escolhe um lugar livre para o novo canal. A campanha grava o ID do quadro, o último passo completo e a posição de destino das duas portas a cada interação. O tempo parcial de escuta é descartado ao sair da faixa de ±0,08 MHz, desligar, zerar o volume, pausar, perder o foco ou carregar. Após três segundos contínuos, apenas o quadro selecionado aceita interação por proximidade e linha de visão. Ao carregar uma queda já iniciada, a moldura repousa no chão. Fechar o banheiro mantém a fechadura destrancada.

**Some Signal → Check picture sequence** verifica as cinco posições com a câmera, o alcance, a física e os dois formatos de tela. **Check analogue receiver** testa também os arquivos de campanha e a migração. Os testes usam campanhas temporárias. Para a validação manual, use o Monitor FM apenas no editor. Em uma instalação sem música procure a faixa silenciosa, mantenha a sintonia, saia da inspeção e teste a interação de perto. Repita após reiniciar em cada etapa e depois de fechar as portas.

## Autoria no Blender

O banheiro reaproveita os perfis de marcenaria, janela e materiais da casa. O arquivo de luz usa UV2, quatro rebatimentos difusos e 48 amostras por texel. O cubemap HDR é capturado dentro da sala e usa projeção de caixa. Para refazer os assets use Blender 4.3, Python com NumPy, xatlas e OpenCV, na raiz do projeto.

```sh
export ATLAS_PYTHON="$(command -v python3)"
blender -b -t 8 --python-exit-code 1 -P Tools/study.py -- --bath
blender -b Tools/Bath.blend -t 8 --python-exit-code 1 -P Tools/study_bake.py -- --bath
python3 Tools/study_pack.py --bath
```

Depois da importação na Unity, use **Some Signal → Generate corridor**. O gerador une os acabamentos de cada quadro sem alterar o FBX original e monta as duas folhas de porta nas dobradiças.

## Primeiras manifestações sonoras

Coloque `ParanormalBreath1.ogg`, `ParanormalBreath2.ogg`, `ParanormalSteps1.ogg` e `ParanormalSteps2.ogg` em `Assets/Resources/Audio`. Cada evento escolhe uma das duas variações disponíveis. A respiração toca em 3D, uma única vez ao cruzar o limite interno do banheiro destrancado. Os passos vêm do corredor após 1,8 s de recepção contínua da música canvas, com o jogador próximo ao rádio. O áudio da música não é interrompido. Os dois eventos gravam seus próprios flags opcionais no save v2; saves anteriores continuam compatíveis. Arquivos ausentes não consomem o evento. O teste de campanha verifica persistência e reset.

## Aparição atrás do jogador no escritório

A Ouvinte II está em `Assets/Art/Models/Ouvinte/Ouvinte.fbx`. A geração da cena monta o prefab em `Assets/Generated` com cinco materiais, usando a captura HDR do escritório e os mapas de pele e tecido. A malha estática tem 207.794 triângulos e usa a base anatômica do MakeHuman. O sistema ajusta a altura para 1,72 m. Em cópias com cena já gerada, regenere o corredor para atualizar a referência.

A aparição só ocorre no escritório, após liberar a pista do quadro, fora do modo de inspeção do rádio, em pontos livres a pelo menos 1,5 m, até 35° para cada lado da direção oposta à câmera. A entidade permanece parada e fica visível quando o jogador se vira em sua direção. Quando cabeça ou tronco entram na região legível da tela com linha de visão livre, inicia uma contagem de 1 s. Ao fim desse segundo desaparece instantaneamente, mesmo se o jogador continuar olhando; desviar a câmera não reinicia a contagem. Aparições não vistas expiram após 18 s e não consomem o limite; o contador antigo de aparições invisíveis é reiniciado uma única vez, preservando o restante do save. O reflexo do piso exclui a camada 26. Sair do escritório, inspecionar o rádio ou chegar a menos de 80 cm também encerra o evento. Não há colisões, sombras, ataque, perseguição ou efeitos sonoros adicionais. As aparições são raras, com contagem persistente por campanha. O teste de campanha verifica os limites de visão e persistência; a aparência do modelo deve ser conferida em Play Mode.
