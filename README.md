# Some Signal · A casa do retransmissor

Corredor estático em primeira pessoa na Unity **6000.0.83f1**, com URP 17.0.4. O rádio, os botões e as portas fazem parte da decoração. A cena não tem eventos, sustos ou interações.

![Vista da entrada com a janela ao fundo](Docs/Entry.jpg)

As imagens desta página são prévias no Blender dos FBX reimportados com o lightmap final. A prévia usa AgX e aproxima os reflexos. O jogo usa ACES, projeção local das sondas, compressão e pós-processamento da Unity.

| Aparador e receptor | Segundo trecho |
| --- | --- |
| ![Rádio e livros](Docs/Console.jpg) | ![Radiador e porta de saída](Docs/Gallery.jpg) |

[Ver os painéis, a maçaneta e o interruptor de perto](Docs/Door.jpg)

## Abrir e jogar

1. Abra a raiz no Unity Hub com o editor indicado acima e deixe o Package Manager concluir a importação.
2. Em um checkout novo, o editor gera `Assets/Generated/Corridor.unity`. Ao atualizar uma cópia com a cena antiga ou trocar de plataforma, execute **Some Signal → Generate corridor**. O comando salva novamente a cena gerada.
3. Use WASD e mouse no PC. Esc libera o cursor e um clique recupera o foco. No Android, mova o analógico esquerdo e arraste o dedo direito para olhar ao redor.

O fluxo **Build Some Signal APK** do [Evergrove-unityport](https://github.com/arthurkarger/Evergrove-unityport/actions/workflows/build-some-signal.yml) obtém a main deste repositório, verifica a arte offline e chama `SomeSignalAndroidBuild.Build`. O identificador continua sendo `com.somesignal.game`. O APK é o arquivo `SomeSignal.apk` do artefato `Some-Signal-Android`.

## Cena e materiais

O corredor tem 1,92 m de largura e pé-direito de 2,58 m. A altura da câmera é 1,64 m. A janela recuada e as luminárias marcam a curva. O receptor de madeira e latão, com escala em português, define a identidade visual da casa.

Os seis FBX contêm 115 malhas trianguladas em setores, 22.174 triângulos e 17 acabamentos compartilhados. A geometria de colisão é independente. As paredes e o piso são superfícies voltadas para dentro. Os perfis dos rodapés e sancas têm seções abertas no lado oculto. A trama do rádio foi projetada de uma malha densa sobre uma superfície de dois triângulos por interseção de raios.

- UV0 usa metros e dimensões físicas dos materiais. Albedo em sRGB. As texturas lineares `_Surface` armazenam XY da normal tangente, oclusão e rugosidade em RGBA. A fração metálica é constante por acabamento.
- UV1 da malha (UV2 na Unity) endereça um atlas de 2048 × 2048. O Cycles calcula a luz difusa direta e indireta, com três rebotes difusos e fontes de área. O shader lê o quadrado da amostra linear multiplicado por quatro. Este lightmap independente da Unity pode ser importado em CI sem GPU.
- Três panoramas HDR do próprio cenário alimentam reflection probes locais. O vidro da janela combina uma paisagem noturna e reflexos, sem transparência em tempo real.
- A cena usa oclusão estática calculada pelo editor, static batching, SRP Batcher e nenhuma luz em tempo real. A câmera recebe ACES, ajuste de exposição e bloom sutil.
- Android usa escala de renderização de 90%, FXAA, mipmaps e ASTC 4×4 ou 6×6. Os cubemaps HDR usam RGBAHalf com faces de 128 px. PC usa escala integral, SMAA alto e faces de 256 px.

## Recriar a arte

Para abrir a cena na Unity basta o conteúdo versionado. Os passos abaixo são para alterar a geometria ou a iluminação. Use Blender 4.3.2 com Cycles e FBX, Python 3, curl e a fonte DejaVu Sans. Execute a partir da raiz.

```sh
python3 -m pip install numpy scipy pillow xatlas==0.0.11
export ATLAS_PYTHON="$(command -v python3)"
# Opcional, apenas para refazer as texturas com os scans originais
python3 Tools/surfaces.py ../relay-scan-cache
# Refazer geometria, atlas, bake e capturas
blender -b --python-exit-code 1 --python Tools/build_models.py -- --author
blender -b --python-exit-code 1 --python Tools/build_models.py -- --finish --grille
# Verificar a integridade e reimportar os FBX
blender -b --python-exit-code 1 --python Tools/build_models.py
blender -b --python-exit-code 1 --python Tools/check_fbx.py -- --preview
```

O primeiro passo de autoria salva `Tools/Geometry.blend`. O segundo salva `Tools/Relay.blend` com luzes e materiais, exporta os FBX e atualiza os hashes em `Tools/bake.json`. Preserve os FBX e o atlas gerados juntos. Um novo empacotamento das ilhas muda as coordenadas do lightmap. O comando padrão chamado pelo Evergrove verifica esse conjunto, sem refazer a iluminação a cada APK.

## Validação de desempenho

60 FPS é a meta no S24 Ultra. Um quadro precisa caber em 16,67 ms. Em um aparelho físico, medir tempos de CPU e GPU na entrada, junto ao rádio e olhando de volta da porta final, inclusive após dez minutos. Registrar resolução, aquecimento e percentis de tempo de quadro. A contagem de triângulos e a conclusão da build não medem o desempenho no aparelho.

[Referências e créditos](Docs/References.md)
