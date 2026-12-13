# Luz da casa do retransmissor

A câmera, a malha e os materiais são os mesmos nas duas revisões. A nova luz branca vem das luminárias e da abertura da janela. A luminária de leitura retém uma tonalidade um pouco mais quente junto ao rádio.

## Antes e depois

As imagens abaixo são PNGs do editor da Unity no perfil Android, sem retoque. A câmera de entrada está em X = 0 m, Y = 1,64 m e Z = 1 m, olha ao longo do eixo Z e usa campo vertical de 59°. Cada par conserva posição, rotação, campo de visão e resolução de 1536 × 710. A exposição usa o valor estabilizado de cada versão. As capturas usam SMAA alto por serem quadros isolados. No jogo há histórico de TAA e controles de toque.

| Antes · aaead42 | Depois · 4748cb9 |
| --- | --- |
| ![Entrada antes](Review/BeforeEntry.png) | ![Entrada depois](Review/Entry.png) |
| ![Aparador antes](Review/BeforeRadio.png) | ![Aparador depois](Review/Radio.png) |
| ![Janela antes](Review/BeforeWindow.png) | ![Janela depois](Review/Window.png) |
| ![Galeria antes](Review/BeforeDoor.png) | ![Galeria depois](Review/Door.png) |

[Arandela](Review/Sconce.png) · [Relógio](Review/Clock.png) · [Sentido inverso](Review/Reverse.png)

### Medições na imagem de entrada

| Região ou indicador | Antes | Depois |
| --- | ---: | ---: |
| Parede direita · mediana R / G / B | 93 / 88 / 78 | 93 / 96 / 92 |
| Teto central · mediana R / G / B | 106 / 96 / 79 | 101 / 99 / 92 |
| Piso central · mediana R / G / B | 53 / 43 / 33 | 53 / 50 / 43 |
| Luma mediana da imagem (0–255) | 72,9 | 70,6 |
| Pixels com os três canais ≥ 250 | 1,177% | 1,243% |
| Pixels com luma < 8 | 0,003% | 0,123% |

As regiões de medição, em pixels a partir do topo esquerdo, são x 980–1079 e y 228–414 na parede, x 670–838 e y 50–171 no teto e x 734–839 e y 510–689 no piso. Os valores são códigos de tela após a curva de tom. O comando `python3 Tools/compare.py pasta-antes pasta-depois` usa os dois conjuntos completos das capturas da Unity.

### Inspeção das contribuições

| Luz direta | Luz indireta |
| --- | --- |
| ![Difusa direta](Review/DirectDiffuse.png) | ![Difusa indireta](Review/IndirectDiffuse.png) |
| ![Especular direta](Review/DirectSpecular.png) | ![Especular indireta](Review/IndirectSpecular.png) |

[Emissão](Review/Emission.png) · [Visibilidade especular](Review/Visibility.png) · [Densidade UV2 relativa à projeção](Review/Density.png)

A curva de tom é aplicada a cada visualização separadamente. A soma dos PNGs não reproduz a imagem final. No piso, o reflexo planar inclui os difusores visíveis e aparece na vista de reflexão ambiente.

| Arandela de entrada apagada | Somente a janela | Todas apagadas |
| --- | --- | --- |
| ![Sem arandela](Review/EntryOff.png) | ![Janela](Review/WindowOnly.png) | ![Tudo apagado](Review/AllOff.png) |


## Resultado da compilação

O [job de validação no Evergrove-unityport](https://github.com/arthurkarger/Evergrove-unityport/actions/runs/49053335826/job/151032386839) compilou a [revisão 4748cb9](https://github.com/arthurkarger/Some-Signal/commit/4748cb91099f2bfcae98cbf3990f90a0d5317a7a) em ARM64 IL2CPP. O editor confirmou 157 malhas, 53.159 triângulos, 24 materiais e 21 camadas especulares. A geração da cena e os 18 renders terminaram sem erro de importação nem aviso de compilação do shader da casa. O pipeline verificou a assinatura com apksigner. O APK baixado passou por um segundo teste de integridade do arquivo e contém a cena e a biblioteca IL2CPP ARM64.

[APK assinado](https://github.com/arthurkarger/Evergrove-unityport/actions/runs/49053335826/artifacts/16670556349) · [Capturas completas da Unity](https://github.com/arthurkarger/Evergrove-unityport/actions/runs/49053335826/artifacts/16670636028)

SHA-256 do APK extraído do ZIP — `3ac31d34c91cddb9dcc94fb3358fc40c06bb874c7f59059b95aefc9f9e49a81a`

A primeira versão do novo cálculo apresentou 2,007% de pixels quase brancos na entrada. O ajuste final usa uma curva contínua de luminância acima de 0,46 antes do ACES, com preservação das proporções RGB. O percentual caiu para 1,243%, ligeiramente acima dos 1,177% originais. Ainda há branco intenso no difusor e na parede adjacente. A mediana do piso subiu de 44,4 para 50,2 em luma de tela. A diferença entre o maior e o menor canal mediano da parede caiu de 15 para 4 níveis, sem aumento da mediana global da imagem.

O reflexo e a leitura HDR bruta ignoram a curva de realces. A leitura da entrada, em ponto flutuante antes do pós-processamento, deu p01 de 0,00258, mediana de 0,06250, p99 de 2,05932 e máximo de 52,18021 nas duas compilações do novo sistema. Com os seis canais desligados, o máximo foi 0,00000. Um único quadro estático não valida a estabilidade do histórico temporal durante transições.

O Unity Profiler registrou 174.902.440 bytes (166,8 MiB) em nove objetos de iluminação, incluindo a matriz especular, e 387.733.430 bytes (369,8 MiB) de alocação total rastreada no editor. O backend foi llvmpipe, LLVM 15.0.7. Os valores incluem o ambiente de autoria e representações em memória do editor. Não permitem deduzir os tempos de quadro ou a memória gráfica do S24 Ultra.

## O que foi corrigido

Antes, um único atlas armazenava a soma da luz dos emissores, da contribuição direta e dos rebotes. O brilho especular usava um único vetor dominante. A exposição consultava um campo que permanecia igual mesmo com uma fonte desligada. Oclusão adicional escurecia uma iluminação difusa que já incluía as sombras das junções. A dispersão do ar era calculada em volumes esféricos fixos.

O novo cálculo separa as seis fontes. Uma alteração de intensidade afeta a emissão do vidro, os mapas de luz direta, os rebotes, a resposta especular, a medição da exposição e o reflexo do piso. Foram removidos os volumes de brilho e a atenuação difusa duplicada. As alterações não geram eventos no jogo.

## Calibração

| Fonte | Fluxo de projeto | CCT | Dimensões usadas na amostragem |
| --- | ---: | ---: | --- |
| Arandela da entrada | 785 lm | 5.650 K | raio de 8,3 cm e altura de 23,8 cm |
| Arandela do aparador | 365 lm | 5.250 K | raio de 8,3 cm e altura de 23,8 cm |
| Arandela da galeria | 775 lm | 5.450 K | raio de 8,3 cm e altura de 23,8 cm |
| Pendente | 980 lm | 5.550 K | raio de 12,8 cm e altura de 17,4 cm |
| Luminária de leitura | 104 lm | 3.960 K | raio de 5,1 cm e altura de 3,2 cm |
| Janela | 172 lm admitidos antes das travessas | 6.680 K | abertura de 83 × 130 cm |

As temperaturas vêm da aproximação do lugar planckiano. A adaptação de Bradford leva um branco de 4.820 K ao branco D65 de exibição. A normalização por luminância preserva o fluxo ao variar a temperatura. Não há filtro azul de tela. A distribuição de luz dos difusores é analítica. Os parâmetros são escolhas de projeto, sem medição de uma lâmpada específica nem arquivo IES de fabricante. A abertura lambertiana está atrás das travessas da janela e usa a geometria para limitar a entrada de luz. A vista noturna original foi preservada.

Uma unidade linear representa 40 cd/m² na convenção de autoria. A medição de exposição usa uma estimativa direcional das sondas, uma referência EV100 e limites de −0,12 a +0,94 EV para a compensação. A transição para uma área clara é mais rápida. ACES, dithering e bloom com limiar e limite de intensidade tratam os realces. O grão ficou desligado. A aproximação da exposição e os valores simulados de iluminância não constituem calibração fotométrica de um aparelho físico.

## Transporte e sombras

1. O Blender lê os seis FBX publicados. As posições, as duas coordenadas UV e amostras lineares dos albedos alimentam o integrador em C++ com Embree 4 e OpenMP. A malha de transporte usa as ferragens como bloqueadores e os difusores como fontes extensas.
2. Cada fonte usa amostragem estratificada, cosseno do receptor, queda inversa ao quadrado e área finita. O limite de amostras é 128 para a iluminação elétrica e 256 para a janela. Fontes distantes recebem menos amostras. A geometria determina a largura da penumbra. O deslocamento de origem é 0,45 mm. As quatro fontes principais ocupam canais separados em 4K, e a janela e a luminária de leitura usam 2K. Os mapas armazenam irradiância direta dividida por π, com codificação logarítmica.
3. O cálculo indireto constrói uma matriz esparsa de visibilidade sobre um atlas 2K. Cada ponto usa 256 direções de hemisfério com importância por cosseno. Os sete rebotes transportam energia RGB por superfície com refletância difusa local. Raios que atingem o verso de paredes são rejeitados. A consulta nas bordas busca um ponto próximo sobre a mesma face ou sobre material compatível com normal e distância coerentes. Há dilatação de margens e filtragem bilateral antes da compressão.
4. Cada fonte conserva sua própria iluminação indireta RGB, codificada por raiz quadrada. Os seis campos ocupam três imagens de 2048 × 4096. O estado nominal lê uma versão somada de 2048 × 2048. O erro absoluto no percentil 99 entre as duas decodificações foi 0,00237 por canal linear antes do ASTC.
5. A normal de oclusão, calculada pelas direções livres, e a visibilidade a até 19 cm atenuam o reflexo ambiente. A luz difusa indireta só recebe o detalhe de oclusão do material. As superfícies estáticas já contêm a visibilidade de contato. Não há SSAO sobreposto.
6. As 192 sondas cobrem quatro alturas, com adensamento na curva, nas fontes e no aparador. Cada uma integra 2.048 direções e guarda harmônicos esféricos de primeira ordem por fonte. Um ajuste de posição afasta amostras do móvel. O menor índice de validade foi 99,66%. Esse índice conta raios que encontraram a frente de uma superfície ou uma superfície bifacial. Não equivale a uma medida de erro da luz. A interpolação rejeita segmentos que atravessam o canto da parede. O grupo da Unity armazena posições. O campo que alimenta a exposição e a API de consulta é próprio.

## Resposta dos materiais

O shader usa luz linear HDR, Cook–Torrance com distribuição GGX, Smith correlacionado e Fresnel de Schlick. A normal do material corrige a resposta por pixel em relação ao cosseno já integrado. A largura do brilho inclui o ângulo aparente da fonte e a variação subpixel das normais. A partição de energia reduz a parcela difusa conforme a refletância especular. O cálculo é uma aproximação de fonte extensa, sem integração LTC em tempo real.

Três pontos de captura usam projeção por caixa e transição contínua na curva. Para cada ponto, seis panoramas e uma camada somada recebem pré-filtragem GGX. A tabela split-sum de 128 × 128 usou 1.024 amostras por célula. O shader usa uma matriz de texturas com 21 camadas e escolhe o mip pela rugosidade. Os EXR alimentam as Reflection Probes convencionais do editor. O shader da casa usa os dados de radiância por fonte, de modo que as sondas fixas não preservem luzes apagadas.

No piso, uma câmera espelhada em ponto flutuante exclui a camada das tábuas. O reflexo substitui o brilho direto da luminária onde cobre o quadro, para evitar contá-lo duas vezes. A borda volta gradualmente às sondas. A imagem é reutilizada enquanto vista e estado luminoso permanecerem iguais. A resolução por eixo é metade da principal, limitada em largura a 1.024 px no Android e 1.600 px no PC.

## Estados de luz

O método abaixo atua sobre o componente da câmera principal. A cena não chama o método automaticamente. O último parâmetro é o tempo de transição em segundos.

```csharp
var circuit = Camera.main.GetComponent<RelayCircuit>();
circuit.SetLevel(RelayCircuit.Lamp.Entry, 0f, 0.35f);
```

O valor 1 restaura a contribuição nominal. A janela tem um canal independente. Os controles globais `direct` e `indirect` permitem inspecionar os grupos separadamente. Para consultar o campo em um objeto móvel, use `SampleIndirect(posicaoMundial, normalMundial)`. Não há objetos móveis iluminados no corredor atual. Novos objetos precisam de um receptor compatível. A alteração da posição de uma luminária, dos bloqueadores ou da cor das superfícies exige novo bake.

## Medições reproduzíveis

O comando `python3 Tools/measure_light.py` recupera UV2 diretamente dos FBX e decodifica os mapas gravados. As leituras da tabela estão em lux simulados, anteriores à resposta da câmera e à compressão de plataforma. Cada linha representa um ponto, sem média regional.

| Receptor | Direta | Indireta | Total | Entrada apagada | Só a janela |
| --- | ---: | ---: | ---: | ---: | ---: |
| Piso na câmera | 4,18 | 8,54 | 12,72 | 1,90 | 0,20 |
| Piso na arandela | 4,91 | 13,43 | 18,34 | 3,70 | 0,36 |
| Piso na porta | 8,98 | 11,41 | 20,39 | 11,83 | 0,75 |
| Piso no rádio | 7,82 | 13,93 | 21,76 | 17,66 | 1,36 |
| Piso na curva | 19,41 | 26,74 | 46,15 | 44,95 | 2,89 |
| Piso no relógio | 4,69 | 14,40 | 19,09 | 19,06 | 0,19 |
| Teto sobre a arandela | 177,78 | 48,07 | 225,85 | 1,73 | 0,24 |
| Centro do teto | 37,07 | 15,17 | 52,24 | 1,94 | 0,24 |

O segundo cálculo completo em uma cópia separada, com oito threads em CPU AMD EPYC 9V74, levou 96,2 s. O maior RSS de processo filho foi 5,37 GiB na máquina de autoria. Os 15 arquivos de iluminação foram idênticos byte por byte. O teste UV2 encontrou 8.672.086 pontos cobertos em 4K e 2.172.166 em 2K, sem sobreposição interior detectada nos centros de texel. Todas as 157 malhas passaram na reimportação, e os seis FBX, materiais de superfície, descritor da casa, controles e áudio foram comparados com a revisão e0f8eb5.

## Escolhas e limites de desempenho

- URP Forward em espaço linear, com SRP Batcher, agrupamento estático, descarte por frustum e oclusão estática. A seleção considera seis fontes fixas com visibilidade pré-calculada. Não foi medido um ganho de Forward+ ou Deferred neste hardware. Não há G-buffer, lista dinâmica de luzes, shadow atlas por quadro ou passe extra de GI em tela. A integração usa ShaderLab/HLSL e as solicitações de câmera do URP. Não há um Scriptable Render Pass proprietário.
- As sombras de área são estáticas. A combinação dos campos no shader substitui a troca de lightmaps completos. Não há APV nativo, Shadowmask da Unity, shadow maps PCSS, GTAO, SSGI, SSR, ray tracing em execução ou HDRP paralelo. Não há névoa global nem volumes de dispersão nas lâmpadas. Os mapas ficam residentes para permitir transições imediatas. Streaming, sombras de objetos móveis e cenários com geometria variável precisariam de outro teste.
- Android usa ASTC 4×4 para mapas de iluminação e PC usa BC7. Ambos preservam escala integral, com TAA alto e muito alto respectivamente. O LUT usa RGBA32. As dimensões e os formatos implicam cerca de 69,3 MiB de mapas 2D com mips e 14 MiB da matriz especular. Essas contas excluem texturas dos materiais, eventuais cópias de CPU, cubemaps, profundidade, TAA e alvos intermediários. São estimativas de armazenamento, sem medição de VRAM.
- O alvo móvel é 16,67 ms por quadro no Galaxy S24 Ultra. O executor não oferece o telefone, uma GPU física nem acesso ao editor interativo. Não há confirmação de FPS sustentado, latência de GPU, largura de banda, consumo de RAM do aplicativo, estabilidade térmica ou qualidade temporal no aparelho. Unity Profiler, GPU Profiler, Frame Debugger, Rendering Debugger e RenderDoc ainda precisam de uma sessão compatível. Não foi gerado executável de PC.

### Teste no aparelho

Com o jogo em primeiro plano e ADB autorizado, `python3 Tools/profile_android.py medicao-s24 --seconds 600` consulta apresentações da superfície do jogo, PSS do processo e estado térmico. O dispositivo precisa expor esses dados. A ferramenta rejeita séries incompletas e foi testada com entradas sintéticas. O intervalo entre apresentações inclui a cadência da tela, portanto não mede isoladamente o tempo da GPU.

Avalie a entrada, o aparador e a galeria com a mesma orientação antes e após aquecimento. Compare p50, p95 e p99 por trecho. Em uma build de desenvolvimento, separe o custo da câmera refletida, do passe de superfície e do TAA no Profiler e no Frame Debugger. Faça uma captura com RenderDoc ou Android GPU Inspector para verificar formatos, carga de textura e tráfego de memória. Repita no PC antes de decidir sobre um caminho adicional de ray tracing.

[Créditos, pesquisas e fotografias de referência](References.md)
