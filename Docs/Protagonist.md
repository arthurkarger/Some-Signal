# Protagonista de Some Signal

O jogador vê o personagem no espelho do banheiro. A jaqueta de trabalho tem um broche com uma pequena forma de onda e uma caneta no bolso. A paleta combina lona verde envelhecida, camisa vinho, jeans escuro e couro. O rosto tem barba curta, olheiras e uma pequena assimetria no nariz e nas sobrancelhas.

## Uso na cena

O gerador monta oito partes a partir de `Assets/Art/Models/Steam/Reflection.fbx`. O FBX tem 68.602 triângulos e usa os materiais de `Assets/Art/Protagonist`. As texturas lineares terminadas em `_Surface` guardam normal XY, oclusão e rugosidade. As mechas, as sobrancelhas e os cílios compartilham uma textura com recorte alfa. O personagem recebe a luz da sonda do banheiro.

O reflexo só entra na captura do espelho, na camada 24. A câmera principal continua em primeira pessoa. Ao inclinar a câmera, o pivô Gaze acompanha o olhar entre −17° e 15°. O controlador compensa o deslocamento dos olhos. A versão do jogo usa peças rígidas, sem custo de deformação do esqueleto. O reflexo ainda desaparece quando o enigma ou a entidade suprimem a imagem.

No Unity, use **Some Signal → Generate corridor** para recriar uma cena antiga. Confira o rosto ao olhar de perto e de lado, incline a cabeça, teste o embaçamento, erre um azulejo e saia do banheiro. Confira também a abertura do quarto e o uso de memória no Android. Os testes externos de geometria e código não medem o tempo de quadro no aparelho.

## Arquivo de edição

O gerador também exporta `Some_Signal_Protagonista.glb` com texturas incorporadas, 94.398 triângulos e um esqueleto de 54 ossos, incluindo olhos, mãos e dedos. Ele usa a postura de repouso mostrada na prévia. Não contém clipes de animação, expressões faciais ou um avatar Humanoid configurado no Unity.

O jogo já inclui os arquivos que usa em execução. Para refazer a arte na raiz do projeto, use Python 3 com NumPy, SciPy e Pillow, e Blender 4.3 com os importadores FBX e glTF. A primeira linha baixa os insumos de modelagem para `build/actor`.

```sh
python3 Tools/Protagonist/prepare.py
python3 Tools/Protagonist/surfaces.py
blender -b --python-exit-code 1 -P Tools/Protagonist/model.py -- export
blender -b --python-exit-code 1 -P Tools/Protagonist/check.py -- --rig
blender -b --python-exit-code 1 -P Tools/Protagonist/model.py -- portrait 60
blender -b --python-exit-code 1 -P Tools/Protagonist/model.py -- full 46
```

## Créditos de arte

- [MakeHuman Community](https://github.com/makehumancommunity/makehuman/tree/a8bc2d54ff0ac92e78ff71431b1023eda42bf482/makehuman/data), malha hm08 e alvos de anatomia, CC0.
- [MakeHuman System Assets](https://static.makehumancommunity.org/assets/assetpacks/makehuman_system_assets.html), CC0. Foram adaptados o conjunto male_casualsuit05, shoes03, short01, eyebrow009 e os olhos high-poly, brownlight e grey.
- [Skins 02](https://static.makehumancommunity.org/assets/assetpacks/skins02.html), textura de pele de jartur69 adaptada para a barba e os detalhes do rosto, CC0.

As referências visuais orientaram o tom e os materiais. O personagem não usa recursos extraídos de Resident Evil.
