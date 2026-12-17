# The Listener • mapa de integração

O ponto de partida é a árvore do commit d449b34e, com Unity 6000.0.83f1 e URP 17.0.4. O construtor gera a cena do corredor, o escritório e o banheiro. Os assets de cena gerados não ficam versionados.

| Sistema existente | Limite de integração |
|---|---|
| CorridorBuilder, StudyBuilder, PictureBuilder e SteamBuilder | Usar a montagem atual do jogador e referências de cena. Não criar outro jogador. |
| CorridorWalk e WalkMotion | Observar câmera e passos confirmados pelo deslocamento. Preservar E, joystick, mouse e multitoque. |
| HousePuzzle e StudyDoor | Observar apenas usos aceitos e aberturas físicas. Não forçar fechaduras ou mexer no inventário. |
| BathroomCampaign e BathroomPuzzleController | Apenas Press no quarto acerto muda Complete. O evento real é emitido após o checkpoint. A prévia do Editor trabalha em uma cópia. |
| RadioCampaign, PictureClue e RadioCampaignStore | Integrar a memória como extensão do save v2 e manter o backup, a seed, os quadros, as frequências e as 24 ordens. |
| AnalogRadio, FmBand e ReceiverSound | Observar o RX-47 sem trocar o dial, a estação ou a posição do ponteiro. Proteger as duas pistas e as transmissões especiais. |
| PeripheralSpirit e ParanormalAudio | Preservar encontros e sons anteriores à conclusão. Reutilizar o modelo, os limites da malha e a camada 26. |
| RelayCircuit, RelayOptics e BathroomReflectionController | Respeitar a iluminação pré-calculada, as máscaras e as capturas existentes. Usar apenas alterações transitórias com restauração. |
| CampaignReview, PuzzleReview, WhisperInspector e Tools/check_steam.sh | Estender a validação existente com campanhas descartáveis e cenários isolados. |

A árvore inclui o ponto de entrada SomeSignalAndroidBuild.Build e a geração da cena no Editor. Os dois workflows locais são para Blender e áudio de porta. Nenhum deles gera o executável Windows ou Android.

## The Listener • implementação e validação

### Quando a Ouvinte desperta

1. O quarto acerto de uma combinação legítima chama `BeginListener(false)` dentro de `RadioCampaign.Press`. O marco e o resultado do banheiro entram no mesmo checkpoint. Em seguida, o evento `OnBathroomPuzzleCompleted` permite que o componente desativado volte a executar. A inscrição permanece válida durante a dormência.
2. O componente confere a identidade da instância da campanha, a seed, a porta desbloqueada, a revelação, a escuta e a conclusão. A prévia do banheiro isola a cópia antes de qualquer acerto. Até a conclusão, o sistema anterior continua responsável pela entidade. A nova percepção, os perfis, os emissores e o planejador permanecem ausentes.
3. A configuração padrão reserva 13 s de silêncio. Se houver uma posição válida e nenhuma interação prioritária, uma batida distante marca a transição. Sete segundos depois começa a observação. Os primeiros 16 s de observação ficam reservados à aprendizagem. Perder o foco, pausar ou iniciar uma nova campanha interrompe efeitos transitórios.
4. A progressão é independente da possibilidade de tocar a batida. Um checkpoint durante a espera preserva a fase e o tempo já registrados. Um save antigo com o banheiro concluído entra na observação sem repetir a batida.

### Como ela decide

O sistema roda localmente. As decisões dependem da seed, do histórico e da ordem dos estímulos recebidos. A simulação física pode diferir entre dispositivos.

- **Percepção.** A visão parte de um ponto de observação na casa. A análise usa linha de visão, distância, projeção na câmera, tempo de fixação e limites dos objetos. Uma fila circular de 12 sons recebe passos reais, porta, água, registro e sintonia. A distância, o espectro, as paredes e a abertura das portas atenuam os indícios. Ouvir o chuveiro não prova que o jogador ainda está no banheiro. Há 16 pontos candidatos. O corpo precisa caber fora do enquadramento, respeitar a abertura entre áreas, a distância mínima de 2,15 m, a iluminação e os colisores. A presença usa o mesmo modelo do jogo. A orientação da cabeça usa deformação suave dos vértices em torno do pescoço do FBX estático.
- **Aprendizado.** Nove estimativas comportamentais variam com a confiança e com observações contraditórias. Oito traços de personalidade derivados da campanha condicionam sete dimensões emocionais. A memória guarda até 16 eventos recentes e 24 episódios relevantes. Repetições reforçam um episódio e a relevância decai com o tempo. Um efeito ignorado perde valor. Se o jogador saiu de vista, a falta de evidência não equivale a desinteresse.
- **Decisão.** O planejador compara observar, estudar reações, atrair, influenciar o rádio, exercer pressão e recuar. Prazo, compromisso mínimo e histerese evitam mudanças contínuas. Entre as táticas permitidas, cada ação recebe uma pontuação que considera contexto, histórico, custo e intervalos de recuperação. Permanecer em silêncio tem pontuação própria. Uma única ação pode ocupar o diretor. A janela de avaliação distingue aproximação, afastamento, giro e indiferença.
- **Efeitos reversíveis.** Batidas, passos, respiração e ruído do trinco reutilizam clipes da casa com uma fonte espacial e filtro de oclusão. A silhueta usa a Ouvinte já carregada. A queda gradual de energia preserva o nível original. O espelho pode omitir temporariamente o corpo auxiliar. O RX-47 recebe uma pequena alteração da interferência somente fora das estações e durante a manipulação do aparelho. A tolerância padrão à estática é de 22 s. A entidade não altera frequências, portas, pistas, inventário ou controles.
- **Prioridade narrativa.** Para uma sequência futura, guardar o retorno de `ReserveStory()` e chamar `Dispose()` ao final. As reservas aceitam aninhamento. `ReportInteraction` recebe tipo, origem e intensidade. Há entradas para tentativa, erro, abandono, retorno e solução. Nenhum erro dos dois primeiros enigmas alimenta a Ouvinte. Os sinais de enigmas posteriores foram exercitados em testes e aguardam esses conteúdos.
- **Save.** O arquivo radio-campaign.json v2 mantém a cópia de segurança existente. O campo opcional listener contém JSON próprio v1 com seed, fase, relógio, perfil, traços, humor, episódios, aprendizado, contadores de objetivos, pressão, histórico e intervalos. Valores não finitos, vetores de dimensão inválida, outra seed ou bloco ilegível invalidam somente a memória opcional. Uma campanha incompleta ignora o campo. Estados físicos, raios e dados da simulação de desenvolvimento não entram no save. O estado ativo recebe checkpoints nas transições relevantes e a cada 15 s de observação. Uma interrupção abrupta pode perder observações posteriores ao último checkpoint.

### Configuração e ferramentas

`Assets/Listener.asset` reúne os parâmetros em um ScriptableObject referenciado pelo construtor da cena. O Inspector valida configuração ausente, ações duplicadas, prazos e limites. As varreduras padrão ocorrem a cada 160 ms no desktop, 230 ms em mobile e 360 ms no perfil econômico abaixo de 5.000 MB de RAM declarada. Sem contato, o intervalo cresce em 50%. Há um orçamento por ação. A alteração de vértices só gira a cabeça quando a propriedade do modelo recebe um ângulo. Requer conferir a deformação com cabelo e acessórios no dispositivo.

No Editor, iniciar Play Mode na casa e abrir **Some Signal → Listener • Diagnostics**. Em Development Build, usar F9 ou cinco toques simultâneos. A área LIVE é de leitura. SANDBOX cria outro registro e outro gerador aleatório. É possível testar despertar, estática, observação insistente, erros, prioridade narrativa, memória, emoções e serialização. A consulta de posição faz apenas verificações geométricas. O painel não encena manifestações na campanha. A interface e os cronômetros do painel são excluídos da versão final.

### Arquivos desta atualização

| Pasta | Novos | Alterados |
|---|---|---|
| Assets | Listener.asset e seu .meta | — |
| Assets/Editor | ListenerDebugWindow.cs | CorridorBuilder.cs, SteamBuilder.cs, PuzzleReview.cs |
| Assets/Scripts | ListenerActivationGate.cs, ListenerDirector.cs, ListenerDebugPanel.cs, ListenerInput.cs, ListenerPerception.cs, ListenerBehavior.cs, ListenerMemory.cs, ListenerPsychology.cs, ListenerPlanner.cs, ListenerSpace.cs, ListenerRadio.cs, ListenerNarrative.cs, ListenerWorld.cs, ListenerState.cs, ListenerPersistence.cs, ListenerSettings.cs e seu .meta | BathroomCampaign.cs, BathroomPuzzleController.cs, CorridorWalk.cs, HousePuzzle.cs, PeripheralSpirit.cs, RadioCampaign.cs, ReceiverSound.cs, RelayCircuit.cs |
| Assets/Shaders | — | Study.shader |
| Tools | ListenerChecks.cs | check_steam.cs, check_steam.sh |
| Docs | Listener.md | — |

### Evidência e limites

| Verificação executada | Resultado |
|---|---|
| Lógica C# pelo Mono, reproduzível com `sh Tools/check_steam.sh` em um ambiente com mcs e Mono | 89.148 verificações aprovadas no conjunto completo, incluindo 10.000 seeds, 198 centros de FM e 24 combinações. O teste usa a lógica de produção e substitutos para matemática básica, metadados de áudio e serialização do Unity. |
| Portas lógicas de ativação | Campanha nova, primeiro enigma, porta, acionamento do chuveiro, revelação, sintonia, erros, três acertos e prévia isolada mantiveram a dormência. O quarto acerto iniciou a espera uma vez. A recarga no meio da espera preservou o relógio. |
| Memória e migração | Recarga em disco, save anterior, memória ilegível, vetor inválido, dados prematuros, reforço, decaimento, inversão de hábitos e retorno de uma campanha concluída passaram. O teste em disco usa DataContractJsonSerializer no lugar de JsonUtility. |
| Comportamento | Testes de decisão cobriram compromisso, expiração, conflitos, restrições de roteiro, custo, repetição, ausência de opções, interrupção, estática, aproximação, retirada, sinais apenas sonoros e recuperação. |
| Dados e vozes | Os 65 campos de configuração de primeiro nível coincidiram com os padrões C# e o GUID do script foi conferido. As 24 transcrições existentes coincidiram com os clipes, IDs e sequências dos assets. As vozes em inglês já estavam na árvore de partida. |
| Compilação externa | Roslyn compilou os scripts de execução com símbolos Windows, Android, Android de desenvolvimento e Editor. Foram usadas DLLs UnityEngine, referências .NET Standard 2.1 e substitutos mínimos de URP. SteamBuilder, WhisperInspector, CampaignReview, PuzzleReview e ListenerDebugWindow passaram por compilação separada com APIs de Editor substituídas. |
| Shaders | glslang compilou os estágios de vértices e fragmentos de Study, Shower e BathroomMirrorCondensation com funções auxiliares de URP substituídas. Importação ShaderLab e variantes reais de plataforma seguem pendentes. |

**Medição isolada.** Após 4.000 amostras de aquecimento, uma execução Mono de 100.000 amostras sintéticas consumiu 124,97 ms de tempo decorrido e registrou 0 bytes de alocação gerenciada na thread medida. Houve 4.321 decisões, incluindo 3.943 escolhas de silêncio. As demais foram 12 batidas, 17 passos, 90 respirações, 96 silhuetas, 50 interferências, 41 oscilações de energia, 50 alterações do espelho e 22 ruídos de trinco. São escolhas em cenários sintéticos com disponibilidade variável. O trecho medido exclui física, renderização, GUI, áudio, arquivos e serialização. Esses dados não estimam FPS nem a incidência real de aparições.

**Validação em aberto.** Não havia Editor Unity, Windows ou Galaxy S24 Ultra conectado neste ambiente. Nenhum APK ou executável Windows foi gerado. A geração da cena, o PuzzleReview em física real, as entradas de teclado e toque, a mixagem espacial, os planos de reflexo, o isolamento de malhas e as mudanças nas portas ainda precisam ser verificados em Play Mode e nos dois players. O teste de reação a giro durante a visão direta e a calibração artística dependem da cena. Os pontos são fixos para a planta atual. A postura não substitui um esqueleto animado.

Para medir no aparelho, comparar um percurso reproduzível com o rádio e o banheiro antes e após a ativação. Gravar CPU, GC Alloc, memória, GPU, renderização e estabilidade térmica, com o painel fechado. Conferir os marcadores Listener.Perception, Listener.Memory, Listener.Behavior, Listener.Planning, Listener.Decision, Listener.Manifestation, Listener.WorldInteraction e Listener.Radio. Repetir com uma porta fechada, o aparelho sintonizado em cada pista especial e um save retomado durante a recuperação. A meta de 60 FPS no S24 Ultra permanece sem medição.
