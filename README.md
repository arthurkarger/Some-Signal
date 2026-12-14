# Some Signal · A casa do retransmissor

Um corredor residencial em primeira pessoa na Unity **6000.0.83f1** com URP **17.0.4**. A casa tem paredes pintadas, piso de madeira, uma janela de guilhotina e um rádio no aparador. Não há inimigos, sustos ou eventos programados.

## Galeria — 14 de dezembro de 2026

Capturas reais do jogo, renderizadas na Unity durante a [build Android #49326737242](https://github.com/arthurkarger/Evergrove-unityport/actions/runs/49326737242). Sem spoilers da progressão.

![Corredor principal](https://raw.githubusercontent.com/arthurkarger/Evergrove-unityport/main/docs/some-signal-gallery/Entry.png)

| Corredor | Janela |
| --- | --- |
| ![Corredor em sentido inverso](https://raw.githubusercontent.com/arthurkarger/Evergrove-unityport/main/docs/some-signal-gallery/Reverse.png) | ![Janela à noite](https://raw.githubusercontent.com/arthurkarger/Evergrove-unityport/main/docs/some-signal-gallery/Window.png) |

| Escritório | Mesa de trabalho |
| --- | --- |
| ![Interior do escritório](https://raw.githubusercontent.com/arthurkarger/Evergrove-unityport/main/docs/some-signal-gallery/Study.png) | ![Detalhes da mesa](https://raw.githubusercontent.com/arthurkarger/Evergrove-unityport/main/docs/some-signal-gallery/OfficeDesk.png) |

| Rádio RX-47 | Banheiro |
| --- | --- |
| ![Receptor ligado](https://raw.githubusercontent.com/arthurkarger/Evergrove-unityport/main/docs/some-signal-gallery/RX47On.png) | ![Interior do banheiro](https://raw.githubusercontent.com/arthurkarger/Evergrove-unityport/main/docs/some-signal-gallery/Bath.png) |

![Detalhes da pia e do espelho](https://raw.githubusercontent.com/arthurkarger/Evergrove-unityport/main/docs/some-signal-gallery/Vanity.png)

[Comparação de iluminação e relatório técnico](Docs/Lighting.md) · [Referências e créditos dos materiais](Docs/References.md)

## Abrir e jogar

1. Abra a raiz no Unity Hub e deixe o Package Manager concluir a importação.
2. Em um checkout novo, o editor gera `Assets/Generated/Corridor.unity`. Ao mudar de plataforma ou atualizar uma cópia existente, use **Some Signal → Generate corridor** para regenerar a cena.
3. No PC, use WASD e mouse. Esc libera o cursor e um clique retoma o controle. No Android, arraste à esquerda para mover com o analógico invisível e à direita para olhar em volta.

No escritório, use **E** ou toque na mão branca para operar o RX-47. [Controles, frequências por campanha e testes do rádio](Docs/FM.md).

O fluxo [Build Some Signal APK](https://github.com/arthurkarger/Evergrove-unityport/actions/workflows/build-some-signal.yml) do Evergrove-unityport obtém a main deste repositório e chama `SomeSignalAndroidBuild.Build`. O identificador Android é `com.somesignal.game`. O APK está no artefato `Some-Signal-Android`. As capturas do editor ficam no artefato `Some-Signal-Review`.

## Conteúdo

O corredor tem 1,92 m de largura e 2,58 m de altura. A câmera fica a 1,64 m do ponto de origem do jogador, com campo vertical de 59°. Seis arquivos FBX contêm 157 malhas, 53.159 triângulos e 24 acabamentos compartilhados. A colisão é independente da geometria visível.

UV0 usa escala métrica. O albedo é sRGB, com normais tangentes XY, oclusão e rugosidade empacotadas em RGBA linear. A metalicidade é constante por acabamento. A segunda coordenada UV recebe luz direta, indireta e visibilidade. O deslocamento das sombras é calculado na geometria, sem projetores de sombra em tempo real.

## Recalcular só a luz

O jogo e a CI usam os mapas versionados. A autoria de iluminação parte dos FBX publicados e conserva as ilhas UV. Ambiente testado em Linux com Blender 4.3.2, GCC, OpenMP e Embree 4.3.3. A compilação precisa dos cabeçalhos do pacote libembree-dev e da biblioteca libembree4.so.4. Use um ambiente Python com NumPy, OpenCV, Pillow e OpenEXR.

```sh
python3 -m pip install numpy opencv-python-headless pillow OpenEXR
python3 Tools/relight.py
python3 Tools/measure_light.py
blender -b --python-exit-code 1 --python Tools/build_models.py
blender -b --python-exit-code 1 --python Tools/check_fbx.py -- --preview
```

Ajuste fluxos, dimensões e temperaturas em `Tools/emitters.py` antes de recalcular. A prévia do Blender serve para verificar o posicionamento e a luz difusa. Para conferir a resposta final do shader use **Some Signal → Capture corridor**. Os arquivos são salvos em `build/Review`.

## Autoria de geometria e materiais

Estes comandos opcionais recriam os modelos e as UVs. Use-os apenas quando for mudar a arte. O gerador das texturas usa curl e as fontes DejaVu Sans e Serif.

```sh
python3 -m pip install xatlas==0.0.11
export ATLAS_PYTHON="$(command -v python3)"
python3 Tools/surfaces.py ../relay-scan-cache
blender -b --python-exit-code 1 --python Tools/build_models.py -- --author
blender -b --python-exit-code 1 --python Tools/build_models.py -- --finish --grille
```

O primeiro passo salva `Tools/Geometry.blend`. O segundo exporta os FBX, salva `Tools/Relay.blend` e chama o mesmo cálculo de luz. Os arquivos Blender intermediários ficam locais. O manifesto em `Tools/bake.json` protege a associação entre modelos, superfícies, configuração de autoria e dados de iluminação.
