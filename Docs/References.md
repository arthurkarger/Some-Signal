# Direção de arte e fontes

## Estudo visual

Foram consultados os [quadros da gameplay de PS4 de KRYS9984](https://www.youtube.com/watch?v=GPiRyG-T-Ok&t=66s), a [segunda sequência de gameplay](https://www.youtube.com/watch?v=ELogIiS2YhI) e as [capturas de Silent Hill Memories](https://www.silenthillmemories.net/silent_hills/pt_walkthrough_en.htm). As proporções abaixo são decisões de projeto para Some Signal.

- A entrada de P.T. alterna superfícies largas com pequenos objetos na altura dos olhos. A perspectiva é reforçada pelo rodapé e pela sanca. No corredor novo, essas linhas passam a enquadrar a janela de guilhotina na curva.
- A reflexão no chão da referência tem contornos difusos. A rugosidade das tábuas foi preservada e o acabamento metálico ficou restrito às ferragens e detalhes do rádio.
- Nos planos próximos, o contraste de escala entre interruptores, molduras e objetos de mesa torna o espaço reconhecível. O aparador tem 1,21 m de comprimento, o rádio mede 53 cm e o eixo da maçaneta fica a 1,05 m do chão.
- A luz das arandelas perde intensidade antes da porta seguinte. Uma contribuição fria perto da janela separa os dois trechos. A iluminação indireta mantém a leitura da madeira nas sombras.

A fotografia do [Cochran Chapel Chateau](https://www.houzz.com/photos/cochran-chapel-chateau-french-country-hall-dallas-phvw-vp~157625277) e o [corredor residencial de Parkview Boulevard](https://www.compass.com/homedetails/1047-Parkview-Blvd-Pittsburgh-PA-15217/16992Q_pid/) ajudaram a comparar as proporções das guarnições, o brilho das superfícies envernizadas e os agrupamentos de quadros. As fotos de casas têm mais luz natural. A comparação de brilho noturno usa o [trecho inicial de P.T.](https://www.simplelove.co/entry/20140814/1407991257).

Na revisão anterior, a comparação da primeira captura móvel com a referência mostrou quatro diferenças.

| Região | Diferença observada | Intervenção |
| --- | --- | --- |
| Teto e arandelas | Globos claros sem detalhe e halo amarelo largo | Novas ferragens de bronze, cilindro de vidro frisado, fonte extensa e anel aberto para passagem de luz |
| Meio da parede | Manchas visíveis à distância e contraste alto na textura | Reboco sob pintura de baixo contraste, oclusão de contato e desgaste concentrado na base |
| Chão | Piso quase preto e pouco reflexo da janela | Tábuas em 4K, iluminação indireta em cinco rebotes, reflexo planar filtrado pela rugosidade |
| Curva | Janela azul contra um fundo escuro | Duas folhas recuadas, caixilho de madeira e pendente de vidro que separa os planos |

As imagens de referência e as capturas de comparação externas ficaram fora dos ativos do jogo.

## Revisão da luz e da escala

Na segunda captura móvel, a tampa das arandelas deixava discos escuros no teto, e o eixo da imagem levava a uma janela larga. O novo conjunto de bronze tem aros vazados e hastes curvas. As cortinas têm larguras e quedas ligeiramente diferentes. O campo vertical de 59° reduz a distorção nas bordas e aumenta a escala aparente da janela e dos quadros. A tonalidade do assoalho e a rugosidade do verniz foram ajustadas para preservar a leitura dos veios nas sombras.

A palestra [In-Game and Cinematic Lighting of The Last of Us, GDC 2014](https://www.gdcvault.com/play/1020475/In-Game-and-Cinematic-Lighting) orientou o estudo da direção dominante e das sombras de contato. O [relatório da Capcom sobre o RE ENGINE](https://www.capcom.co.jp/ir/english/data/pdf/annual/2025/annual_2025_01.pdf#page=25) apresenta diferentes soluções para iluminação de interiores. A primeira revisão usou Cycles. O cálculo atual usa interseções no Embree e uma matriz de transporte difuso em espaço de superfície. O URP resolve o relevo e os reflexos em tempo real.

## Referências técnicas da iluminação por fonte

- O [relatório técnico da Capcom de 2016](https://www.capcom.co.jp/ir/english/data/pdf/annual/2016/annual_2016_10.pdf#page=4) e o [material de produção de Resident Evil 7](https://residentevil.com.br/noticias/o-making-de-resident-evil-7-parte-2/) motivaram a preservação da escala dos materiais. O estudo do RE ENGINE e de Resident Evil Requiem ajudou a separar o transporte calculado durante a autoria do custo por quadro. A composição de P.T. orientou a comparação de penumbra e reflexo no eixo do corredor.
- [PBRT, fontes de área](https://www.pbr-book.org/4ed/Light_Sources/Area_Lights) e [modelos de microfacetas](https://www.pbr-book.org/4ed/Reflection_Models/Roughness_Using_Microfacet_Theory) fundamentam o tratamento de emissores extensos, oclusão geométrica e rugosidade.
- [Real Shading in Unreal Engine 4, SIGGRAPH 2013](https://blog.selfshadow.com/publications/s2013-shading-course/karis/s2013_pbs_epic_slides.pdf) descreve a decomposição da integral de iluminação especular ambiental. A implementação usa uma tabela gerada pelo próprio projeto e visibilidade de Smith correlacionada.
- [NVIDIA Developer, Integrating Dynamic Diffuse Global Illumination](https://developer.nvidia.com/blog/an-engineers-guide-to-integrating-ddgi/) aborda vazamentos e visibilidade na interpolação de sondas. A casa usa sondas estáticas e rejeita segmentos que cruzam a parede da curva.
- [GPUOpen, Stochastic Screen Space Reflections](https://gpuopen.com/manuals/fidelityfx_sdk/techniques/stochastic-screen-space-reflections/) foi consultado para avaliar traçado na tela, custo e tratamento de informações ausentes. O piso plano permite refletir também o que sai da tela.
- A documentação da Unity sobre [Render Graph](https://docs.unity3d.com/6000.0/Documentation/Manual/urp/render-graph-optimize.html), [caminhos de renderização](https://docs.unity3d.com/6000.0/Documentation/Manual/urp/rendering-paths-comparison.html) e [cenários das APV](https://docs.unity3d.com/6000.0/Documentation/Manual/urp/probevolumes-bakedifferentlightingsetups.html) embasou a escolha de um único passe de iluminação por material e dados próprios por emissor.

## ambientCG

[Fabric030](https://ambientcg.com/view?id=Fabric030), sob [CC0](https://docs.ambientcg.com/license/). A trama das cortinas usa a cor clareada, normal OpenGL, oclusão e rugosidade da digitalização em 1K.

[Metal032](https://ambientcg.com/view?id=Metal032), de Lennart Demes, sob [CC0](https://docs.ambientcg.com/license/). A base recebeu dois acabamentos. O latão tem reflexo mais definido e o bronze tem pátina mais escura. O mapa de metalicidade original é uniforme e foi substituído por um coeficiente por material.

## Poly Haven

Os ativos abaixo são [CC0](https://polyhaven.com/license). Os mapas foram recortados, recoloridos ou reempacotados para o projeto. As imagens dos quadros e a vista de fundo usam recortes de fotografias panorâmicas.

| Fonte | Autores | Uso |
| --- | --- | --- |
| [Old Wooden Floor 01](https://polyhaven.com/a/old_wooden_floor_01) | Charlotte Baglioni e Dario Barresi | Tábuas do piso |
| [Plastered Wall 02](https://polyhaven.com/a/plastered_wall_02) | Charlotte Baglioni | Reboco e relevo |
| [White Stucco](https://polyhaven.com/a/white_stucco) | Amal Kumar | Camada de pintura e sancas |
| [Wood Cabinet Worn Long](https://polyhaven.com/a/wood_cabinet_worn_long) | Dimitrios Savva e Rico Cilliers | Portas, rádio e aparador |
| [Fine Grained Wood](https://polyhaven.com/a/fine_grained_wood) | Rob Tuytel | Microtextura adaptada para superfícies pintadas e pátina |
| [Decrepit Wallpaper](https://polyhaven.com/a/decrepit_wallpaper) | Rob Tuytel | Máscara de desgaste e umidade |
| [Lake Pier](https://polyhaven.com/a/lake_pier) | Alexander Scholten | Gravura do cais |
| [Drakensberg Solitary Mountain](https://polyhaven.com/a/drakensberg_solitary_mountain) | Dimitrios Savva e Jarod Guest | Paisagem de montanha |
| [Autumn Forest 01](https://polyhaven.com/a/autumn_forest_01) | Andreas Mischok | Fotografia de mata |
| [Lakeside Night](https://polyhaven.com/a/lakeside_night) | Greg Zaal e Jarod Guest | Fundo da janela |
