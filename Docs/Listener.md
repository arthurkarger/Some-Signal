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
