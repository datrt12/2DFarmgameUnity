# Cocotas Farm — Starter: guia de instalação

O Starter é a amostra grátis do Cocotas Farm: tudo o que um joguinho de fazenda precisa, e uma demo jogável no Godot
que usa tudo isso. O pacote Godot pede o **Godot 4.3 ou mais novo** e foi **testado no Godot 4.7.2**. Os nomes de
arquivo, de nó e de código ficam em inglês, como no pack.

## 1. O que vem no pack

- **Chão:** 4 gramas e os autotiles de terra arada seca e úmida (16 tiles de canto cada), com um TileSet pronto e
  pequeno.
- **Plantações:** cenoura e tomate em 4 estágios: broto, médio, maduro (com o balanço de 2 quadros) e murcho.
- **Ferramentas:** a enxada e o regador (vazio, meio e cheio).
- **O Fazendeiro:** parado e andando, nas 4 direções.
- **UI do ciclo de plantar:** hotbar (fundo, slot e slot selecionado), painel de madeira 9-slice, botão de texto
  (normal, hover e pressionado), moedas (ícone e placa), indicadores de solo seco e regado, marcador da grade e a fonte
  Fredoka (SIL Open Font License).
- **Ícones de produto:** cenoura e tomate.

| Pasta | Para que serve |
|---|---|
| `godot/addons/cocotas/` | **Para o Godot:** `farm/starter/` tem a arte, o TileSet, os SpriteFrames, as cenas e a demo; `core/` tem os scripts comuns a todos os packs Cocotas. |
| `atlas/` | Folhas para os outros motores (seção 4). |
| `png/` | Cada peça como PNG solto, RGBA de 32 bits. |
| `svg/` | As fontes vetoriais, com as camadas nomeadas: escale para qualquer tamanho, troque as cores. |
| `fonts/` | A Fredoka (variável) e a licença dela, `OFL.txt`. |
| `palette/` | A paleta da série: `palette.gpl` (GIMP, Krita, Aseprite) e `palette.hex`. |
| `preview/` | As imagens da loja. |

## 2. Godot 4: instalar e jogar a demo

1. Copie a pasta `godot/addons/cocotas/` para dentro do projeto, para ela virar `res://addons/cocotas/`. Se você já
   tem outro pack Cocotas, deixe a cópia juntar as pastas e sobrescrever: o `core/` é igual em todos os packs.
2. Abra `res://addons/cocotas/farm/starter/demo.tscn` e aperte F6.

**Como a demo funciona.** Ande com WASD ou as setas, ou clique numa célula: o Fazendeiro anda até o lado dela e
trabalha nela.

| Fazer | Como |
|---|---|
| Preparar o canteiro | Com a enxada (tecla 1), clique na grama |
| Plantar | Clique num canteiro vazio e escolha a cenoura ou o tomate no painel (ele mostra o tempo e o preço) |
| Regar | Com o regador (tecla 2), clique num canteiro seco. A planta só cresce em terra úmida |
| Colher | Clique na planta madura: as moedas sobem e o canteiro volta a ficar seco e vazio |

Espaço ou E trabalha a célula na frente do Fazendeiro, e Esc fecha o painel de sementes. O Fazendeiro do Starter só
fica parado e anda, então ele trabalha sem animação de ação. A demo inteira é um script só, legível,
`farm/starter/demo.gd`: aproveite o que precisar.

## 3. Usar as peças no seu jogo

### 3.1 O TileSet do chão
O `farm/starter/cocotas_starter_ground.tres` tem 3 fontes e 1 conjunto de terrenos (*Match Corners*):

| Id da fonte | Fonte | Terreno |
|---|---|---|
| 0 | `grass` (as 4 gramas) | 0 grass |
| 2 | `tilled_dry` (16 tiles de canto) | 1 tilled_dry |
| 3 | `tilled_wet` (16 tiles de canto) | 2 tilled_wet |

Adicione uma **TileMapLayer**, carregue o TileSet, pinte a grama com o pincel comum (selecione as 4 gramas e ligue
**Place Random Tile**) e depois a terra arada com o pincel de terreno, com pelo menos 2 células de largura. Regar é
trocar a fonte e manter a posição no atlas:

```gdscript
const DRY := 2
const WET := 3

func water(ground: TileMapLayer, cell: Vector2i) -> void:
    if ground.get_cell_source_id(cell) == DRY:
        ground.set_cell(cell, WET, ground.get_cell_atlas_coords(cell))
```

### 3.2 Canteiro exato na célula (o que a demo faz)
O pincel de terreno põe a terra meio tile para dentro da área pintada. Para canteiros que ocupam exatamente uma célula
do jogo, a demo usa **grade dupla**: ela guarda o solo de cada célula no script, e a camada `Ground`, deslocada
(-32, -32), desenha um tile por canto de célula. O tile em (x, y) olha as 4 células em volta daquele canto,
(x - 1, y - 1), (x, y - 1), (x - 1, y) e (x, y), escreve 1 para arada e 0 para grama, e usa o tile com esses 4 dígitos
(tudo 0: uma grama). Os 4 dígitos ficam assim nos atlas:

| linha \ coluna | 0 | 1 | 2 | 3 |
|---|---|---|---|---|
| 0 | `0000` | `0100` | `1001` | `0010` |
| 1 | `0001` | `0011` | `0111` | `1010` |
| 2 | `0110` | `1101` | `1111` | `1011` |
| 3 | `1000` | `0101` | `1110` | `1100` |

Cada célula fica feita de 4 quartos de 4 tiles de canto, então regar uma célula só troca apenas os 4 quartos dela
pelos mesmos quartos do `tilled_wet.png`, numa segunda camada de tiles de 32 px (`WetSoil`). Veja `_paint_corner()` e
`_paint_wet()` no `demo.gd`.

### 3.3 Plantações
Instancie `farm/starter/crop.tscn` (classe `CocotasCrop`) no centro de uma célula do chão
(`TileMapLayer.map_to_local`). A planta fica no pé, 18 px abaixo do centro da célula, e o nó tem `y_sort_enabled`
ligado: ligue também no nó pai.

```gdscript
var crop := preload("res://addons/cocotas/farm/starter/crop.tscn").instantiate() as CocotasCrop
crop.crop = CocotasCrop.Crop.TOMATO      # o Starter tem CARROT e TOMATO
crop.stage = CocotasCrop.Stage.SPROUT
crop.position = ground.map_to_local(cell)
add_child(crop)
crop.grow()                # broto -> médio -> maduro
if crop.can_harvest():     # verdadeiro só no maduro
    crop.queue_free()
crop.wilt()                # o estágio murcho
```

O sinal `stage_changed` dispara a cada mudança. As outras 9 culturas estão no pack Crops & Tools.

### 3.4 O Fazendeiro
Instancie `farm/starter/character.tscn` (classe `CocotasCharacter`, um `CharacterBody2D`). O nó fica no pé; ponha os
personagens num `Node2D` com *Y Sort Enabled*.

```gdscript
farmer.go_to(target)       # anda até lá e emite arrived
farmer.walk(CocotasCharacter.Direction.EAST)   # toca o andar; quem move o nó é o seu código
farmer.stop()              # parado
farmer.look_toward(point)  # vira para um ponto
```

`speed` define a velocidade (a animação acompanha). No Starter ele só fica parado e anda: as 15 animações de ação
(arar, regar, colher, cortar...) e as ferramentas na mão vêm no pack The Farmer, e aí a mesma cena toca todas.

### 3.5 Ícones
```gdscript
var hoe := CocotasTools.icon("hoe")
var can := CocotasTools.watering_can(CocotasTools.Level.HALF)   # EMPTY, HALF ou FULL
var tomato := CocotasProduce.icon("tomato")                     # "carrot" ou "tomato" no Starter
```

São recursos `AtlasTexture` de 64 × 64 (`farm/starter/icons/` e `farm/starter/produce/`): use num `TextureRect`, num
`Button` ou num `Sprite2D`.

### 3.6 Peças de UI
Os PNGs estão em `farm/starter/ui/`. Estique os painéis com um **NinePatchRect** (ou um **StyleBoxTexture** num
Theme) e estas margens:

| Peça | Tamanho | Margens 9-slice (esquerda, topo, direita, base) |
|---|---|---|
| `panel_wood` | 192 × 192 | 40, 40, 40, 44 |
| `hotbar_background` | 192 × 88 | 26, 26, 26, 28 |
| `button_text_normal`, `_hover`, `_pressed` | 160 × 64 | 24, 22, 24, 26 |
| `coins_sign` | 200 × 56 | 28, 0, 28, 0 (só estica na largura) |
| `hotbar_slot`, `hotbar_slot_selected`, `coins_icon`, `soil_dry`, `soil_watered`, `grid_marker` | 64 × 64 | não esticam |

A demo monta o Theme dela no `demo.tscn`: a Fredoka no peso 600 (uma `FontVariation` de `fonts/Fredoka-VF.ttf`), os
botões de texto como `StyleBoxTexture` e o texto creme com contorno escuro.

## 4. Outros motores

Use os PNGs soltos de `png/` ou estas folhas de `atlas/` (sem margem e sem espaçamento):

| Folha | Grade | O que fica onde |
|---|---|---|
| `atlas/grass.png` | 4 × 1, 64 px | `grass_1` a `grass_4` |
| `atlas/tilled_dry.png`, `atlas/tilled_wet.png` | 4 × 4, 64 px | os 16 tiles de canto (ordem no 3.2) |
| `atlas/crops_carrot_tomato.png` | 5 × 2, células de 64 × 128 | linha 0 cenoura, linha 1 tomate; colunas: broto, médio, maduro, murcho e o 2º quadro do maduro (a planta fica no pé da célula) |
| `atlas/tools_hoe_watering_can.png` | 4 × 1, 64 px | enxada, regador vazio, meio e cheio |
| `atlas/produce_carrot_tomato.png` | 2 × 1, 64 px | cenoura, tomate |
| `atlas/farmer_body_idle_walk.png` | 6 × 8, 128 px | linhas 0 a 3: parado sul, norte, oeste, leste (4 quadros, 4 fps); linhas 4 a 7: andando sul, norte, oeste, leste (6 quadros, 10 fps). O pé fica em (64, 114) de cada quadro |

A terra arada segue a mesma regra de cantos do 3.2: no Tiled, adicione um **Corner Set** e marque os cantos pelos 4
dígitos de cada nome.

## 5. Usar vários packs juntos (Using several packs together)

- **Godot:** todo pack Cocotas instala em `res://addons/cocotas/`. Os arquivos de cada pack ficam em `farm/<pack>/`
  (este, em `farm/starter/`), então um pack nunca sobrescreve a arte de outro. A pasta `core/` tem os mesmos arquivos
  em todos os packs: quando a cópia pedir para sobrescrever, aceite. Nenhuma classe de script (`class_name`) é
  declarada duas vezes.
- **Os packs completos têm preferência:** os scripts do `core/` procuram a arte em todos os packs instalados, os
  completos primeiro e o Starter por último. Com o pack The Farmer instalado, o Fazendeiro desta demo ganha todas as
  animações; com o Crops & Tools, o `CocotasTools` acha todos os ícones de ferramenta, e o `crop.tscn` daquele pack tem
  as 11 culturas (o `crop.tscn` do Starter continua com a cenoura e o tomate).
- **O pack Ground:** o TileSet dele usa os mesmos ids de fonte para os mesmos tiles (0 grama, 2 arada seca, 3 arada
  úmida), e o `fills.png` dele começa com estas 4 gramas. Uma camada pintada com o TileSet do Starter continua com os
  mesmos tiles se você trocar o TileSet dela para `farm/ground/cocotas_ground.tres`.
- **Arquivos soltos:** os nomes de arquivo não se repetem entre os packs da série. Quando o Starter e um pack completo
  trazem o mesmo arquivo, é o mesmo arquivo, byte a byte, então extrair os dois na mesma pasta não dá problema.
- **Demos:** a demo de cada pack completo usa só aquele pack e este Starter.

## 6. Versão da Godot Asset Store

O Starter também está na Godot Asset Store, como addon, só com `addons/cocotas/` (os mesmos arquivos Godot daqui, mais
o `README.txt`, o `LICENSE.txt` e o `CHANGELOG.txt` em `addons/cocotas/`). As fontes SVG, os PNGs soltos, as folhas
para outros motores e estes guias estão nesta versão do itch.io.
