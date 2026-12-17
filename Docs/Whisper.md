# Some Signal • The Whisper in the Steam

## Estado da entrega

O código e os assets se integram ao construtor da cena do Unity 6000.0.83f1 com URP 17.0.4. O projeto gera o corredor no Editor e na build Android. A atualização preserva esse processo, o rádio RX-47, o primeiro enigma e os controles existentes. A cena gerada continua fora do Git.

**Há 24 variantes em inglês disponíveis.** Cada uma usa a mesma voz feminina sintética americana (Kokoro-82M, af_heart). As tomadas individuais de “one”, “two”, “three” e “four” foram combinadas com pausas assimétricas, uma segunda camada grave discreta e reverberação curta antes e depois da voz. As gravações são Ogg Vorbis mono de 24 kHz, entre 5,73 e 7,06 s. O jogo não precisa do sintetizador.

O catálogo em `Assets/Resources/BathroomWhispers/` referencia os arquivos em `Assets/Audio/WhisperEN/` pelos GUIDs de importação. O código no nome de cada arquivo coincide com a sequência. O arquivo `3142.ogg` corresponde a `whisper-en-3142` e aos azulejos 3, 1, 4, 2. As variantes usam **Allow Solo Voice** e mantêm a água, as batidas e a interferência do RX-47. O cantarolar infantil ainda não foi fornecido. Ao adicionar essa camada, preencha **Humming** nas variantes sem alterar os IDs ou a ordem.

O teste completo em Unity, Android e PC continua pendente. Não houve build, execução no S24 Ultra ou medição de FPS. A prova de conceito do corpo refletido precisa de revisão artística em cena.

## Como incluir outras gravações

1. Importe os clipes sob `Assets`. O cantarolar pode ser compartilhado. Para áudio posicional, prefira uma gravação mono limpa.
2. Em `Assets/Resources/BathroomWhispers/`, use **Assets → Create → Some Signal → Bathroom transmission**. Escolha um identificador único, estável e sem o prefixo reservado `__`. Arraste a fala para **Voice** e a melodia para **Humming**. Marque **Allow Solo Voice** para uma versão sem cantarolar.
3. Em **Tiles**, registre exatamente os quatro números falados, na mesma ordem, cada um de 1 a 4 e sem repetição. Ouça a gravação para conferir. O validador reconhece sequências inválidas e duplicação de IDs, mas não transcreve o áudio.
4. Ajuste ganho, espera antes da fala, pausa de repetição, largura de banda e distorção. Marque **Available**. Versione o arquivo `.asset`, os clipes e seus `.meta`. Preserve o GUID do script fornecido.
5. Gere a cena com **Some Signal → Generate corridor** e entre em Play Mode. Para validar o áudio de cada variante em uma campanha de teste, deixe só essa variante disponível antes de começar. Evite mudar uma variante já publicada. A remoção ou a troca da ordem associada ao mesmo ID suspende o canal nos saves afetados até a variante original voltar.

## Funcionamento e decisões

- A chave e a porta usam a progressão existente. Com o banheiro desbloqueado, o raio central de até 1,8 m aceita o primeiro alvo livre na sala. O mesmo indicador, tecla E e toque dos demais objetos acionam o registro e os azulejos. O registro de latão gira 125°. Não foi adicionada uma biblioteca de vibração.
- Após 10 segundos contínuos, somente a fração de tempo acima desse limiar alimenta o vapor. A condensação começa a receber os traços ao atingir 52%. O texto leva até 7,6 s, a frequência começa no instante 8,65 s da escrita e é liberada aos 11,9 s. A frio, a revelação completa leva cerca de 25,6 s com o registro aberto. O relógio ambiental continua fora da sala. Abrir a porta acelera a secagem, e o vidro retém água por mais tempo que o ar.
- A máscara desenha “Eu ainda consigo ouvir você.” pelo tempo de percurso do dedo e depois compõe a frequência pelos dígitos do canal. Há variação de espessura, bordas úmidas, microgotas, distorção e perda de nitidez por mip. O reflexo tem câmera fora do eixo, com projeção limitada pela moldura. A camada 24 contém apenas o corpo auxiliar, a 25 isola o vidro e a 23 contém água e vapor. A falha exclui apenas o corpo da captura. O controlador e a câmera principal seguem ativos. Se o renderizador não aceitar o pedido de captura, o material usa o cubemap do banheiro e a ausência do corpo deixa de ser perceptível.
- O projeto não tinha corpo refletido do protagonista. O modelo auxiliar representa cabeça e tronco masculinos com casaco escuro, em pose fixa, acompanhando posição e rotação horizontal da câmera. Essa escolha pode ser revista sem trocar a lógica. Não há animação corporal completa. O reflexo inclui os jatos e omite a névoa suspensa da câmera secundária para evitar o uso da profundidade errada.
- A transmissão ocupa uma lacuna livre no catálogo, em passos de 100 kHz, com meia largura de 400 kHz, tolerância de 65 kHz e pelo menos 100 kHz entre bordas. A seleção do canal e a escolha da gravação usam dois fluxos derivados da seed. O catálogo original permanece intacto. A estação só entra na recepção após a escrita. O rádio precisa estar ligado, audível e em sintonia plena enquanto o jogador o manipula ou está no escritório. Não há espera adicional para liberar os azulejos.
- A mistura usa o barramento do rádio, com estática, interferência, filtro e distorção. O cantarolar, quando presente, e a água recuam durante a fala. A sequência se repete e recomeça ao voltar à faixa. Os nove efeitos novos são Foley procedurais produzidos offline. As cinco camadas de água, a escrita e a respiração são fontes posicionais reutilizadas. A porta atenua e filtra o som. A falha reaproveita `SpiritBreath`. A conclusão toca `CanvasProgress`.
- Os quatro azulejos são peças da parede original. Cada um tem uma fissura e um canal próprio para riscos. O parâmetro **Show Tallies** oculta os riscos para permitir outra máscara. A malha entra até 5 mm e volta, com intervalo padrão de 330 ms. O erro reinicia a tentativa e bloqueia os comandos do enigma por 4,1 / 4,75 / 5,4 s. O Inspector permite ajustar a escalada, limitada a três níveis. A luz pré-calculada recebe atenuação local, preservando parte da contribuição da janela. O fator de perda é limitado a 65%. Não há novo bake de sombras dinâmicas nem flashes.
- A extensão opcional `steam` do save v2 mantém o canal, a exposição, o ID, a ordem, os erros e os marcos de revelação, descoberta e conclusão. A seed e a porta continuam no registro original. Saves antigos recebem o canal livre. Uma campanha ainda sem variante recebe sua primeira variante válida quando ela estiver disponível. Apenas a entrada parcial e os efeitos temporários são descartados ao recarregar. O quarto acerto grava a conclusão e dispara `OnBathroomPuzzleCompleted` uma vez na campanha real. Não há mudança de realidade, desligamento forçado do chuveiro, nova sala, ataque ou alteração da IA.

## Ferramentas e orçamento

No Editor em Play Mode, inspecione **The Whisper in the Steam** depois de destrancar o banheiro. Em Development Build, F8 ou quatro toques simultâneos abrem o painel. As ações de teste usam uma cópia da campanha. **Reiniciar** prepara o teste desde a água fria. **Vapor e escrita** inicia a condensação com o valor escolhido. É possível usar o dial físico na simulação ou simular a sintonia. Sem clipes, a cópia usa 3–1–4–2, sem transmitir uma voz. O painel também permite forçar a falha, revisar o reflexo, concluir e retornar ao save. O progresso forçado não dispara o evento da campanha real. Esses comandos não entram na versão de distribuição.

O pool gráfico reutiliza 476 quadriláteros no Android ou 896 no PC por padrão, sem corpos físicos por gota. A câmera pede profundidade para o vapor visível e restaura a opção anterior. A largura do reflexo segue metade da altura da tela, entre 256 e 512 px no Android e até 768 px no PC. As capturas normais de movimento respeitam intervalos de 49 e 32 ms, com atualização imediata em trocas de visibilidade do corpo e mudanças da porta. O alvo é liberado após inatividade prolongada. As máscaras usam o importador linear do projeto, mipmaps e ASTC 4×4 no Android. São parâmetros de configuração, sem inferência de FPS.

No Profiler, comparar chuveiro desligado, água, vapor diante do espelho e falha. Usar o marcador `Steam.WaterAndMirror`, CPU, GPU, GC Alloc e memória de RenderTextures. No Frame Debugger, conferir as camadas 23–25 e a captura sem o corpo. Repetir os testes com a porta aberta e fechada, girando a câmera e saindo da sala. O painel mostra a resolução e a contagem de capturas.

## Verificações executadas

- `sh Tools/check_steam.sh` usa Mono com o código de campanha, armazenamento, variantes, clima e falhas. O teste substitui JsonUtility pelo serializador DataContract, simula metadados de clipes e fornece as funções matemáticas de recepção fora da Unity. Rodaram **88.712 verificações**. Nas 10.000 seeds testadas houve 198 centros distintos e margem mínima observada de aproximadamente 0,13 MHz. Todas as 24 permutações foram exercitadas. O teste usa diretório temporário.
- `blender -b --python-exit-code 1 -P Tools/check_steam_fbx.py` passou no Blender 4.3.2. Foram reimportadas e validadas as malhas com UV do registro (1.704 triângulos) e do corpo (18.578). Os raios nos quatro centros atingiram o revestimento correto entre 1,168 e 1,255 m. Cada conjunto de 20 vértices se move sem dividir faces. A aproximação do registro estava livre a 0,916 m. Houve prévias dos modelos no Blender.
- As nove faixas Ogg foram decodificadas pelo FFmpeg. Os picos absolutos do PCM a 32 kHz ficaram entre 0,785 e 0,880. A máscara foi inspecionada e o cálculo de endereçamento de símbolos foi verificado para os 206 valores do dial.
- Roslyn compilou os scripts de runtime com módulos UnityEngine 6000.0.83 e .NET Standard 2.1, usando substitutos para APIs da URP, nos modos de pré-processamento Android, Android Development, Windows e Editor. Os dois novos arquivos de Editor e as duas revisões automatizadas foram compilados em uma segunda montagem com substitutos do UnityEditor e do restante do construtor. O glslang compilou os estágios de vértice e fragmento dos três shaders para SPIR-V com funções e macros da URP simuladas. Isso não verifica importação real, empacotamento, IL2CPP nem integração gráfica na Unity.

### Cobertura dos 30 cenários

| Cenários | Evidência e pendências |
|---|---|
| 1–3 | Liga/desliga, quatro ciclos curtos e limiar de 10 s passaram na lógica. Falta testar o registro no dispositivo. |
| 4–6 | Vapor, secagem, condensação e relógio da escrita passaram a 30, 60, 90, 120 e 144 passos por segundo. Falta avaliar a imagem renderizada na URP. |
| 7–9 | Endereçamento da frequência, margens, seleção estável e reordenação de catálogo passaram. |
| 10–11 | Whisper tiny.en transcreveu os 24 Ogg finais. As 24 transcrições conferem com os respectivos campos de ordem, IDs e referências de clipe. Falta avaliar a mixagem no jogo e nos alto-falantes do aparelho. |
| 12–14 | Acertos, erro em cada posição, repetição e limite de escalada passaram nas 24 combinações de teste e nos ensaios temporais. |
| 15–18 | Curvas de luz e respiração, sinal de ocultação e restauração passaram. Distância percebida, sombras, reflexo e retorno visual requerem Play Mode. |
| 19–23 | Simulados descarte da escrita, recarga durante falha e tentativa parcial, conclusão, nova seed e migração v1/v2. Falta encerramento real do processo no aparelho. |
| 24 | Catálogo vazio ou inválido, voz ausente, ID duplicado e mudança de solução foram testados. |
| 25 | Geometria e alcance verificados no Blender. Teclado, mouse, multitoque e ícones aguardam teste no jogo. |
| 26–28 | Verificações externas de compilação e assets passaram com os limites descritos. A validação de cena adicionada a PuzzleReview e as builds Unity ainda não rodaram. |
| 29 | Sem medições de CPU/GPU, memória da build ou estabilidade térmica. |
| 30 | Revisão do caminho de conclusão e teste de persistência confirmaram que a solução só registra o marco, toca o efeito e emite o evento. |

## Arquivos

| Pasta | Novos | Modificados |
|---|---|---|
| Assets/Scripts | BathroomCampaign.cs, BathroomFailureController.cs, BathroomHumidityController.cs, BathroomPuzzleController.cs, BathroomReflectionController.cs, BathroomSound.cs, BathroomTransmissionVariant.cs e seu .meta, BathroomWhisperTransmission.cs, ShowerWaterController.cs | CorridorWalk.cs, HousePuzzle.cs, PictureClue.cs, RadioCampaign.cs, RadioCampaignStore.cs, ReceiverSound.cs, RelayOptics.cs |
| Assets/Editor | SteamBuilder.cs, WhisperInspector.cs | CampaignReview.cs, CorridorBuilder.cs, PuzzleReview.cs, StudyBuilder.cs |
| Assets/Shaders | BathroomMirrorCondensation.shader, Shower.shader, SteamBath.hlsl | Study.shader |
| Assets/Art/Models/Steam | Reflection.fbx, Valve.fbx | — |
| Assets/Art/Steam | Cracks_Surface.png, Mist_Surface.png, Writing_Surface.png | — |
| Assets/Resources/Audio/Steam | Basin.ogg, Drain.ogg, Drops.ogg, Glass.ogg, Knock.ogg, Pipes.ogg, Spray.ogg, Tile.ogg, Valve.ogg | — |
| Tools | check_steam.cs, check_steam.sh, check_steam_fbx.py, steam_foley.py, steam_masks.py, steam_models.py | — |
| Docs | Whisper.md | — |

O corpo deriva de [base.obj](https://github.com/makehumancommunity/makehuman/blob/a8bc2d54ff0ac92e78ff71431b1023eda42bf482/makehuman/data/3dobjs/base.obj) e do [alvo antropométrico](https://github.com/makehumancommunity/makehuman/blob/a8bc2d54ff0ac92e78ff71431b1023eda42bf482/makehuman/data/targets/macrodetails/caucasian-male-young.target) do MakeHuman, ambos identificados como CC0 nos arquivos. Para regenerar, passe esses dois caminhos ao Blender após `--` com `-P Tools/steam_models.py`. Os geradores de máscaras e áudio usam Python, NumPy, SciPy, Pillow e FFmpeg apenas na produção dos assets.
