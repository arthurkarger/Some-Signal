# The Cry Behind the Door

Atualização para Unity 6000.0.83f1 e URP 17.0.4, baseada na revisão aa93b6ee. A cena continua sendo gerada. Não há alterações nos workflows de build, no modelo da casa ou nas soluções dos enigmas.

## Como testar

1. Em uma campanha nova, conclua o enigma dos quadros e depois The Whisper in the Steam. Uma campanha antiga com os quatro azulejos já resolvidos inicia a sequência no próximo carregamento.
2. Depois da confirmação, a casa mantém o áudio ambiente. Em 2 s começa o choro atrás da parede. Em 5,2 s entram os arranhões. Em 7,85 s começa a janela da primeira frase. Sem a gravação, ela dura 3,1 s. Após a cauda de 0,95 s começa a etapa de sintonia do terceiro enigma.
3. A inscrição antiga perde força em 1,4 s. O espelho revela a frequência da bailarina (StackOverflow) em 3,25 s. Se o espelho estiver seco, ligue o chuveiro e aguarde a condensação. O canal continua disponível depois da evaporação.
4. Ligue o RX-47 e mantenha a estação da bailarina em sintonia plena por 10 segundos consecutivos, com o volume acima de 5%, enquanto manipula o aparelho ou permanece no escritório. A música original continua tocando durante a estática, a interferência grave, a redução gradual da luz e a passagem do choro do alto-falante para a porta. Trocar de estação, sair da área de escuta, zerar o volume ou desligar o aparelho antes do limite cancela a exposição. A luz leva até 3,8 s para se recuperar. Uma recarga também reinicia a sintonia parcial.
5. Após os 10 s, a origem física do choro e o sangue persistem independentemente do receptor. Siga o corredor em L de volta à entrada. Use E ou toque na mão junto à maçaneta. A porta continua trancada. A primeira tentativa aciona o trinco e reserva o intervalo da resposta. A mão desaparece enquanto a resposta estiver em andamento.
6. Quando o ícone reaparecer, use a maçaneta de novo. A câmera se aproxima lentamente por 1,95 s. Após 2 s de hesitação, o choro é interrompido na primeira fresta. A folha para brevemente a 9° e 38° e abre até 94°. Aos 10,8 s, o jogador recupera o controle diante do berço vazio.
7. Atravesse a soleira e contorne o berço pelos dois lados. Confira se o verso da porta e o interior estão limpos. Volte ao corredor e recarregue a campanha. A passagem deve permanecer aberta, sem choro ou repetição da cena. O quarto termina aqui, sem outro enigma.

## Adicionar as duas falas

Wall Line já está vinculada ao áudio da parede. Door Line é opcional e usa uma pausa enquanto estiver sem clipe.

| Campo no asset | Arquivo a fornecer | Uso |
|---|---|---|
| Wall Line | `Assets/Audio/BehindDoor/WallLine.ogg` | “Thank you for letting me out.” atrás dos azulejos. Pausa padrão de 3,1 s. |
| Door Line | `Assets/Audio/BehindDoor/DoorLine.ogg` | Frase a definir pelo desenvolvedor. Pausa padrão de 2,6 s após o trinco. |

Importe os arquivos, de preferência mono e com pouco silêncio nas extremidades. Abra **Assets/BehindDoor.asset** e arraste os clipes para **Wall Line** e **Door Line**. Confira os ganhos e a prévia. O diretor usa a duração de cada clipe presente. Versione o asset, os dois áudios e os respectivos arquivos .meta. Nenhum nome de arquivo é carregado por uma busca textual. Para uma cena local anterior à atualização, use **Some Signal → Generate corridor**. O processo Android já chama o gerador.

## Áudio entregue

- [Woman Crying.wav, purplereptar, Freesound 449439](https://freesound.org/people/purplereptar/sounds/449439/), [CC0](https://creativecommons.org/publicdomain/zero/1.0/). Trecho de 4,2 a 10,3 s do MP3 de prévia de alta qualidade, convertido para mono com filtragem e fades.
- [Newborn baby cry, blaubeerbenno, Freesound 690629](https://freesound.org/people/blaubeerbenno/sounds/690629/), [CC0](https://creativecommons.org/publicdomain/zero/1.0/). Prévia de alta qualidade com pausas da tomada, filtragem, conversão mono e fades para repetição.
- Arranhões e interferência são efeitos de foley e ruído gerados offline. Os quatro arquivos finais são Ogg Vorbis mono de 24 kHz. Para regenerá-los, use `python3 Tools/cry_audio.py PASTA` com os dois MP3 de origem nomeados `449439-hq.mp3` e `690629-hq.mp3`. O procedimento requer NumPy, SciPy e FFmpeg.

## Integração e orçamento

- **Campanha.** O quarto acerto em `RadioCampaign.Press` registra a etapa no checkpoint do banheiro. O evento real conecta o diretor à campanha ativa. O modo de ensaio do banheiro é isolado. O diretório e o backup de RadioCampaignStore são preservados. A extensão cry v1 do save v2 armazena canal, fase, tempo e fração da poça. Revelação, descoberta e primeira interação são derivadas da fase. Um carregamento durante a resposta retoma o tempo salvo. A etapa Completed destranca a porta. O campo nurserySeconds registra o avanço da abertura de 0 até 10,8 segundos. Campanhas antigas concluídas começam com a porta destrancada e fechada. A fase da parede pode retomar o último tempo salvo. O autosave da parede e da expansão ocorre a cada 5 s, além das transições e checkpoints existentes.
- **FM.** O espelho usa a frequência de `ballerina` salva na campanha. A música já pode ser ouvida ao desbloquear o banheiro. Só a escuta após a sequência da parede conta para o terceiro enigma. Ao carregar campanhas antigas, o jogo atualiza o número em `cry.channel` e preserva a etapa, a poça e o histórico de escuta.
- **Ouvinte.** O diretor reserva a história com `ReserveStory()`. A condição de prioridade do planejador também verifica o estado da campanha. A observação segue disponível após o despertar. A batida inicial da IA, as aparições e as interferências autônomas aguardam a liberação. Os eventos paranormais avulsos ficam suspensos durante a reserva. A ambientação normal e os controles são mantidos. O evento público `OnEntryAnswered` sinaliza o fim uma vez. Para retomar conteúdo futuro, consultar `Stage`.
- **Som.** Oito fontes são criadas uma vez ao vincular uma campanha concluída e reutilizadas. As falas têm fontes próprias. O centro dos quatro alvos do banheiro determina a origem dos sons de parede. O RX-47 fornece posição, mixer e curva de ganho. A segunda fonte do choro fica 48 cm atrás da entrada, com filtro por distância e abertura das portas, reverberação e uma pequena defasagem temporal na passagem. As camadas sem ganho param de tocar.
- **Luz.** RelayCircuit modula os pesos originais de irradiância direta, indireta e reflexos pré-calculados. Os cinco circuitos elétricos do corredor variam com ruído de baixa frequência em fases distintas. O céu noturno é preservado. Escritório e banheiro compartilham a alimentação do bake secundário. A modulação tem limite de 24 atualizações por segundo e não cria luzes nem altera temperaturas de cor. Ganho médio padrão de 62,5%, limitado a 35–85% durante a fase de instabilidade plena.
- **Entrada.** A porta original é Door_In, em z = 0, atrás do ponto de partida. O alvo invisível da maçaneta fica em (-0,389, 1,047, 0,108) m. O teste usa o raycast, alcance de 1,8 m e projeção de CorridorWalk. O gerador separa a folha original dos batentes e cria a colisão móvel. O material da frente usa a posição de repouso para fixar as manchas à madeira. A face interna usa o material limpo do quarto.
- **Superfície.** Um atlas linear 1024 × 2048 reúne rastro, tempo de chegada e direção local. O gerador calcula caminhos conectados a partir da fresta em uma grade de resistência irregular. No shader, as variações da madeira e da oclusão das juntas modulam altura aparente, absorção, normal, brilho e espessura. O filme modifica o material opaco antes do GGX, Fresnel, sondas HDR e reflexo planar do piso. A soleira recebe a mesma frente de avanço. O escoamento é uma aproximação visual limitada à planta existente. Não há uma malha por gota, pass extra transparente, simulação de fluido na CPU ou material instanciado a cada frame. A textura usa mipmaps, ASTC 4×4 no Android e BC7 no PC. A expansão padrão leva 66 s.
- **Respingos na entrada.** Quando a campanha entra em `Corridor`, o material opaco projeta cinco máscaras independentes sobre a porta e os batentes, as duas paredes com rodapés, o teto e o piso. Os respingos diminuem ao longo dos primeiros 3,52 m. A poça que sai da fresta avança sobre as manchas. A maçaneta mantém parte do brilho do latão.
- **Textura e custo.** `python3 Tools/entry_spray.py` gera `Spray_Surface.png` fora do jogo. O atlas linear de 2048 × 2048 guarda a massa em R, o tempo de chegada multiplicado pela massa em G e as inclinações da normal em BA. As bordas de 16 pixels protegem as ilhas nos mipmaps. O shader varia cor, rugosidade e relevo conforme a superfície e a espessura. Os escorrimentos usam o mesmo progresso salvo da poça. O efeito acrescenta uma amostragem de textura na região atingida e cerca de 5,33 MiB com mipmaps em ASTC 4×4 ou BC7.

## Quarto e abertura

O personagem se move com o CharacterController e a câmera da partida. A Ouvinte aguarda o fim da abertura. O trinco usa Latch, as dobradiças usam Pivot e a madeira usa DoorOpening. A animação preserva o tempo ativo ao pausar e grava a abertura no início, na primeira fresta e ao final. Há checkpoints adicionais ao suspender o aplicativo e nas transições da campanha.

O quarto mede 6,40 × 6,04 m, com pé-direito de 2,89 m. As superfícies estáticas usam UV2 e iluminação difusa calculada no Cycles com quatro rebotes difusos. O mapa de luz tem 2048 × 2048 pixels. Uma sonda HDR com projeção de caixa alimenta os reflexos. As 37 amostras de luz do ambiente atendem à exposição e aos materiais compartilhados. As 34 hastes do berço reutilizam uma malha e um material. A cena oculta o interior até a abertura e usa o portal da soleira para a oclusão.

Os arquivos de execução já estão em Assets. Para refazer a arte, execute na raiz do repositório com Blender 4.3, NumPy, SciPy, Pillow e xatlas disponíveis.

```sh
python3 Tools/nursery_surfaces.py
blender -b --python-exit-code 1 -P Tools/nursery.py
blender -b Tools/Nursery.blend --python-exit-code 1 -P Tools/nursery_bake.py
python3 Tools/nursery_pack.py
blender -b Tools/Nursery.blend --python-exit-code 1 -P Tools/nursery_probes.py
blender -b --python-exit-code 1 -P Tools/check_nursery.py
```

## Diagnóstico e evidências

Em Play Mode, selecione **The Cry Behind the Door** na hierarquia. Em Development Build, abra F10 ou use quatro dedos e escolha a opção do evento no painel do banheiro. A prévia possui um registro próprio, alvos de tempo para os quatro estágios, teste do áudio espacial, controle de tensão e expansão, estado salvo e lista de clipes ausentes. Para escutar as camadas do rádio, ligue o RX-47 e ajuste o volume. Encerre a prévia para voltar à campanha. Os controles de diagnóstico são excluídos da versão de distribuição.

| Verificação realizada | Resultado |
|---|---|
| `sh Tools/check_steam.sh` com Mono | 10.000 seeds e 24 sequências de azulejos. Verifica o número da bailarina, a migração do canal exclusivo, o reinício da contagem ao mudar de estação e a conclusão sem repetição. |
| Transições da porta | Testes em 24, 30, 60, 90, 120 e 144 passos por segundo. Cobertura de tempo contínuo, cancelamento, interrupção a 9,9 s, ausência das falas, durações reais simuladas, novo vapor, recarga, corrupção de frequência, tentativa única, supressão das oito ações da IA e liberação do bloqueio. |
| `python3 Tools/check_cry_assets.py` | Máscaras das cinco superfícies, bordas do atlas, avanço dos escorrimentos, GUIDs, decodificação dos quatro Ogg, alcance geométrico no arquivo Interior.json e crescimento em cinco cortes da máscara. O rastro amostrado cobre de 0,16 a 14,82 m do percurso dobrado. Os 24 vínculos e transcrições anteriores também foram reconferidos. |
| C# externo | Roslyn compilou os scripts de execução com símbolos Android, Windows, Android de desenvolvimento e Editor, usando módulos UnityEngine e substitutos de URP. Compilação separada de SteamBuilder, WhisperInspector, CampaignReview, PuzzleReview, ListenerDebugWindow e BehindDoorInspector com substitutos de APIs do Editor. |
| HLSL externo | glslang compilou vértice e fragmento de RelayInterior, BathroomMirrorCondensation, Study e Shower com auxiliares URP substituídos. |
| Lógica isolada | 100.000 atualizações de corredor em 3,02 ms no Mono, 0 bytes alocados na thread no trecho cronometrado. Exclui renderização, áudio, Unity, física, UI e escrita de save. Não representa tempo de frame. |

**Pendente.** Não havia Unity Editor nem aparelhos de teste disponíveis. Não foram gerados APK ou executável Windows. Faltam importação real dos assets e variantes de shaders, execução de PuzzleReview na cena, controles de teclado e toque, avaliação do reflexo e da poça em movimento, direção e balanço com fones, transições das falas definitivas, CPU/GPU, memória total e teste térmico no Galaxy S24 Ultra. O marcador `Cry.Story` isola a lógica do diretor no Profiler. Conferir também as capturas de RelayOptics durante a oscilação. A meta de 60 FPS permanece sem medição.

## Arquivos

| Pasta | Criados | Alterados |
|---|---|---|
| Assets | BehindDoor.asset e .meta | — |
| Assets/Art/Steam | Entry_Surface.png, Spray_Surface.png | — |
| Assets/Audio/BehindDoor | WallSob.ogg, Grout.ogg, Carrier.ogg, Infant.ogg e seus .meta | — |
| Assets/Editor | BehindDoorInspector.cs | CorridorBuilder.cs, PuzzleReview.cs, RelayImport.cs, SteamBuilder.cs |
| Assets/Scripts | BehindDoorDirector.cs, BehindDoorPreview.cs, BehindDoorSettings.cs e .meta, BehindDoorSound.cs, CryCampaign.cs | BathroomCampaign.cs, BathroomPuzzleController.cs, BathroomReflectionController.cs, CorridorWalk.cs, HousePuzzle.cs, ListenerDirector.cs, ListenerState.cs, RadioCampaign.cs, ReceiverSound.cs, RelayCircuit.cs |
| Assets/Shaders | EntryFilm.hlsl | BathroomMirrorCondensation.shader, RelayInterior.shader |
| Tools | CryChecks.cs, check_cry_assets.py, cry_audio.py, entry_film.py, entry_spray.py | check_steam.cs, check_steam.sh |
| Docs | Cry.md | — |
