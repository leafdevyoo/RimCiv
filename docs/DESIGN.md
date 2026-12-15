# RimCiv: design

Mod para RimWorld 1.6. Inspirado em Rim War e Economics & Demography, com uma regra que eles não têm:

> **Cada pessoa é um `Pawn` real.** Depois da geração fundadora, a população cresce por nascimentos
> e, quando habilitada, imigração externa de adultos. A migração interna sempre transfere pessoas existentes.
> O crescimento independe do desempenho do jogador. Perdas militares não geram reposições.

## Por que não usar o modelo do Rim War

Lido no código do Rim War 1.6:

| Rim War | Problema | RimCiv |
|---|---|---|
| Um colono vale `Rand.Range(0.4, 0.6) * 500` pontos | Números sorteados viram uma base | Colonos são 4 a 6 adultos que saem da população da base de origem |
| Bases ganham de 2 a 3 pontos por dia vezes multiplicadores, até 100 | Cresce independente de haver gente ou terra | Nascimentos e imigração externa opcional dependem das condições de vida |
| Guerra e comércio trocam pontos | Ninguém morre de verdade | Baixas são mortes dos pawns envolvidos |

E na produção do Vanilla Outposts: uma fazenda rende `45 / growDays * yield` por ponto de skill a cada
15 dias, ou seja, 900 de arroz por fazendeiro de nível 10, sem descontar o que ele come.

## Comunidade (`Community`)

Um `WorldObjectComp` adicionado por patch ao `Settlement` do vanilla. A base da IA continua sendo um
`Settlement` normal, então comércio, missões e outros mods que leem settlements seguem funcionando, e o
mod pode entrar em um save existente.

- Os moradores ficam em uma lista própria, fora do `WorldPawns` (mesma técnica do Outpost). Por isso não
  custam nada por tick; recebem `TickMothballed` uma vez por dia.
- A geração fundadora desconta a terra que as vizinhas a até 8 tiles vão dividir (contando as ainda vazias pelo
  tamanho que vão ter), para uma base num núcleo não nascer acima do que a terra sustenta e migrar logo no início.
  Num mundo Povoado de 50%, 48 pessoas migravam no primeiro dia, contra 72 no segundo dia antes disso.
- Cada `Pawn` ocupa cerca de 21 KB no save (medido em um save real com 1306 moradores). O limite do mundo
  é 12 pessoas por assentamento existente, ajustável de 4 a 40: um limite fixo travava mundos grandes, porque
  um mundo com 249 bases já nascia acima de 1200 e ninguém nascia. O limite pode ser desligado e reativado
  em campanha. Conta residentes, grupos em trânsito (exceto libertados) e ausentes, como a auditoria.
  O parâmetro inicial é independente e herda a configuração antiga na primeira leitura.
- A [imigração externa](AI-TEST-1.7.md) considera reserva sazonal após a chegada, moradia, capacidade,
  riqueza por pessoa, bem-estar e paz local. O novo adulto chega sem kit. A IA e a economia decidem seu futuro.
  O jogador precisa habilitar a opção específica para receber imigrantes em aldeias.

## Terra (`TileProfile`)

Cada tile é lido com as mesmas defs e fórmulas que o jogo usa em um mapa, então mods de plantas, biomas e
minérios entram sozinhos.

| Dado | Origem |
|---|---|
| Solo arável | `terrainsByFertility` do bioma, com o ruído de fertilidade do mapa, centrado em 0,5 |
| Melhor cultivo | Plantas não arbóreas com `harvestYield`, `growDays`, `fertilityMin` e `fertilitySensitivity` reais |
| Calendário | Temperatura média de cada mês, com a curva de `Plant.GrowthRateFactor_Temperature` |
| Caça | `WildAnimalSpawner`: 6,25 de massa × densidade, reposição de 1,33 × densidade por dia. Só metade é caçável |
| Coleta | `ForagedFoodPerDayCalculator`, com teto por `plantDensity` |
| Pesca | `MaxFishPopulation` do tile, só com Odyssey e com costa ou rio |
| Pedra e minérios | Relevo define a parte de rocha; `mineableScatterCommonality`, tamanho e rendimento do filão definem a reserva |

Reservas são finitas e valem para todos: `WorldComponent_RimCiv.Mined` lembra o que já saiu de cada tile.

Valores que não vêm do jogo e são regras de design: chuva reduz a colheita (`chuva / 1400`), e a capacidade
considera 3% da terra arável plantada.

Comunidades a menos de 8 tiles dividem a mesma terra: cada vizinho reduz a capacidade em 25% da população dele.

## Trabalho diário (`CommunityWork`)

Cada trabalhador tem 6.300 ticks de trabalho efetivo por dia, a mesma unidade de `sowWork`, `harvestWork` e
da mineração, gastos nesta ordem:

1. **Colher** o que amadureceu. O rendimento depende do skill Plants.
2. **Garantir comida**: caça, pesca e coleta, com mais força quanto menor o estoque.
3. **Plantar**: terra virgem precisa ser limpa antes, e só se planta se a colheita amadurecer antes da geada.
4. **Construir**, se houver materiais guardados.
5. **Materiais**: madeira, pedra e minérios, até um objetivo. Minérios param por valor.

Lavouras são lotes com progresso real: uma aldeia nova não tem colheita antes de plantar e esperar. Frio para
o crescimento e geada abaixo de -2°C mata o lote. A comida guardada estraga 0,2% ao dia (era 0,5%, que comia
quase toda a sobra de quem guarda para o inverno).

**Reserva de inverno**: a meta de estoque é `dias sem colheita no ano + 10`, entre 15 e 50 dias; quem não planta
fica em 15. Abaixo dela o esforço por comida aumenta. O tributo e os contratos não levam a reserva embora.

**Lavoura**: a área plantada cobre `1,2 × consumo` (1,6 com foco em comida), vezes
`(dias de crescimento + dias sem colheita) / dias de crescimento` para encher o estoque antes do inverno, vezes até
1,6 em terra que alimenta o dobro da população (sobra para vender), com teto de 3× e de 3% da terra arável.

**Comércio de comida**: uma base da IA com pelo menos 8 dias além da reserva tem 15% de chance por dia (vezes o
comércio do temperamento, a cada 15 dias) de mandar 2 pessoas com metade da sobra para a base amiga mais
necessitada a até 40 tiles, abaixo da própria reserva e com pelo menos 50 de prata em bens. A troca é de mesmo valor:
voltam com couro, minério, tecido, o que a compradora tiver. Comida que entra como bem vira estoque de comida.

Medido em 30 dias, mundo novo: produção de 1,08 a 1,37 vezes o consumo, estoque médio estável perto da reserva
(cerca de 25 dias), nenhuma base com fome.

**Desenvolvimento**: níveis 0 a 3, com materiais e trabalho. Cada nível dá +8 de moradia e +10% de trabalho.

**Bem-estar**: vem de estoque de comida, variedade de fontes, moradia, nível e bens guardados. Muda o trabalho
(±20%), a natalidade e a mortalidade.

## Gerenciar uma aldeia

**Gerenciar aldeia** mostra a produção, o estoque e o que a terra oferece, e define:

- **Foco**: equilibrado, comida, materiais ou desenvolvimento.
- **Remessas**: desligadas por padrão. Tudo fica na aldeia e vira bem-estar e desenvolvimento.
- Com remessas ligadas: intervalo, reserva de comida, carregadores e o que pode sair.

O comboio só leva o peso que seus carregadores aguentam (`MassUtility.Capacity`), e é gente real na estrada.

**Expedição**: com foco em materiais e sem minério em casa, dois moradores caminham até um tile próximo com
reserva, minerando 5 dias e voltando com o que conseguem carregar.

**Ajuda**: uma aldeia com menos de 6 dias de comida que produz menos do que consome envia uma carta explicando
os números. O jogador manda uma caravana (**Entregar suprimentos**) ou cápsulas de transporte.

## Guarnição e exército (`CommunityGarrison`)

**Definir guarnição** escolhe quais moradores são soldados, e **Estacionar aqui** deixa parte de uma caravana na
aldeia como soldados, com armas e armaduras. Soldados não trabalham, comem normalmente, lutam com força ×1,5 e
gastam 1 remédio a cada 20 soldados-dia. Sem remédios, cada soldado tem +0,1% de chance de morrer por dia.
Nenhuma terra produz remédios: **Entregar suprimentos** tem a opção de comida e remédios, e cápsulas também servem.

Na batalha simulada, quem cai consome o melhor remédio disponível, com chance de `0,4 × potência` de sobreviver.

**Exército** (botão na barra inferior) lista quem marcha contra suas aldeias e, para cada aldeia e caravana,
pessoas, soldados, dias de comida e remédios. Clicar leva até o grupo; vermelho indica pouco estoque. Os dias de
remédios valem para guarnições, porque caravanas não consomem remédio por dia.

**Ataque a uma aldeia**: bases hostis a até 30 tiles escolhem aldeias como alvo se tiverem bando suficiente:
a aldeia não pode ter mais de 1,5 trabalhador por membro do bando, então uma guarnição também dissuade. O bando
se reúne por 3 dias antes de marchar, e a carta sai no começo da reunião, com a estimativa de chegada.

| Na chegada | Resultado |
|---|---|
| Caravana do jogador no tile | Batalha real em mapa temporário. A guarnição entra na caravana e fica nela depois. Se ninguém do jogador ficar de pé, os atacantes levam feridos e animais e seguem para a aldeia em batalha simulada (`HamletBattle`) |
| Sem caravana | `BandBattle`, com moradores, soldados e aliados que estejam de guarda |
| Paz assinada no caminho | O bando volta para casa |
| Aldeia evacuada | O bando volta para casa |

Se a defesa cair, o bando leva 10% da comida e dos bens por sobrevivente. **Evacuar** tira todos em caravana,
com a comida e os remédios que conseguirem carregar. Aliados com aliança defensiva ficam de guarda até a ameaça passar.

## Demografia

- Mortalidade por idade, escalada pela expectativa de vida da raça.
- Casais se formam entre os moradores. Mães de 16 a 45 anos com marido presente têm 40% de chance de
  parto por ano (60 dias), reduzida sem comida ou acima da capacidade.
- Bebês são filhos reais dos pais, com sobrenome, xenotipo e ideologia herdados.
- Sem Biotech não há crianças; o nascimento gera alguém de 14 anos. Esse caminho não foi testado.

## Bandos no mapa (`Band`)

Um `WorldObject` que anda pelo mapa-múndi carregando pawns reais. Missões: migração, suprimentos,
colonos, guerra, raid, ajuda aliada, comboio, imigrantes, expedição, reforços, entrega de contrato e volta para casa. Ninguém é criado aqui: o bando
recebe os pawns da comunidade e os devolve a uma comunidade, ou eles morrem no caminho.

**Fundar uma base da IA** exige pelo menos 9 pessoas e 6 trabalhadores, população em ao menos 50% da
capacidade, 15 dias de comida, 300 de prata em bens, um intervalo de 30 dias e um local com terra para ao
menos 8 pessoas e a 5 tiles de outras bases. Sai um terço da população, de 3 a 6 adultos. Se o local deixar
de ser válido no caminho, eles voltam.

**Onde expandir** (`ExpansionPlan`): a facção escolhe uma meta pelo que lhe falta. Comida vem primeiro (média
abaixo de 15 dias), depois minério (menos de 2.000 de prata em reservas por base), depois fronteira (mais da
metade das bases com inimigo a menos de 12 tiles); sem nada disso, terra boa. Uma amostra de 25% dos tiles a até
25 de caminho recebe nota por capacidade, comida selvagem, minério, proximidade de bases próprias e distância, com
pesos que mudam conforme a meta, e perde pontos a menos de 8 tiles de um inimigo. Fica de fora o local onde
os colonos não sobreviveriam com 20 dias de comida até a primeira colheita ou sem caça suficiente.

**Exércitos**: a base que decide atacar soma 60% dos seus combatentes aos reforços de bases da facção a até 40
tiles. Cada vizinha empresta até 40% dos seus, mantém ao menos 3 em casa e precisa de 10 dias de comida. Os
reforços caminham até a reunião, o exército espera por eles, e as vizinhas ficam mais fracas até a volta.
Depois da campanha, todos voltam para a base líder, e a migração normal redistribui quem passar da capacidade.

**Raids**: o raid do storyteller vira um bando real que sai da base hostil mais próxima, com carta de
aviso. O tamanho vem dos pontos do raid, limitado ao mesmo exército disponível. Insetos, mecanoides
e raids de missão continuam vanilla.

**Raids só do mundo** (`HomeFront`, opção desligada por padrão): o storyteller perde a raid humana daquele turno, sem
outra ameaça no lugar. Facções hostis com gente ao alcance atacam a colônia por conta própria depois de 15 dias de
jogo. A chance diária sobe de 0 a 50% entre 0,5 e 1,5 vezes o intervalo configurado (15 dias, dividido pela
intensidade de guerra). A facção é sorteada pelo número de combatentes, e quem tem urgência alta pesa menos. O tamanho
vem dos pontos de ameaça do storyteller, limitado ao exército real. Uma raid a caminho da colônia segura a próxima.

**Alívio de guerra**: com bando marchando contra a colônia ou uma aldeia, inimigos na colônia, ou até 5 dias depois de
um ataque, 50% das ameaças do storyteller (`ThreatBig`, `ThreatSmall`) não acontecem. Vale nos dois modos. Eventos de
clima, doenças, missões e incidentes forçados não mudam.

**Atacar uma base da IA**: os defensores do mapa são os moradores com 13 anos ou mais. Crianças ficam fora do
mapa e viram refugiadas se a base cair. Sobreviventes voltam para casa depois (`ReclaimSurvivors`).

**Guerra entre IAs**: resolvida por `BandBattle`. Baixas são mortes; ninguém fica ferido por enquanto.

## Capturados (`CommunityCaptives`)

Colonos levados de uma batalha perdida ou sequestrados em raids do jogo ficam presos em uma base real. Comem da
comida dela e aparecem na aba **Exército**, com o local e o preço. Há duas saídas:

- **Resgate**, no ramo Diplomacia, pelo valor de mercado do pawn, com mínimo de 100 de prata. O pagamento vai para
  o estoque da base, e a pessoa caminha de volta.
- **Invasão**: ao atacar a base, capturados e animais roubados aparecem livres no mapa, ao lado do estoque real.

Se a base cair sem ser pelo jogador, os capturados passam para a próxima base da facção; sem nenhuma, são soltos.
O que os atacantes levam no inventário entra no estoque deles ao voltar.

## Eras, oficinas e comerciantes (`CommunityTrade`)

**Era e pesquisa** (`CommunityResearch`): a capital pesquisa a mesma árvore do jogador. A era seguinte custa metade
da soma de `baseCost × CostFactor` dos projetos dela (lidos das defs, inclusive de mods, sem os de Anomaly), com o
mesmo acréscimo de 50% por nível de diferença que o jogador paga. A metade representa o núcleo da era: o jogador usa
uma era muito antes de terminar a árvore, e mods acrescentam muitos projetos laterais.

| Passo | Vanilla + DLCs | Lista de 63 mods |
|---|---|---|
| Neolítico → Medieval | 4.575 | 16.650 |
| Medieval → Industrial | 75.300 | 155.288 |

- **Pesquisadores**: 15% dos trabalhadores da capital (pelo menos 1), os de maior `ResearchSpeed`, passam o dia
  inteiro pesquisando, a `0,00825` ponto por tick de trabalho, a constante do jogo. Saem da força de trabalho antes da
  lavoura, então pesquisar custa comida e materiais.
- **Marcos**: pesquisa industrial exige capital de nível 3; espacial, nível 5.
- **Teto**: Industrial. Facções que já nascem acima pela def, como o Império caído, mantêm a sua era. A opção
  **"Todas as facções podem chegar à era espacial"** (desligada por padrão) libera o passo Industrial → Espacial.
- **Velocidade**: opção de 25% a 400%.
- Contato com comerciantes de outra era rende 300 pontos ao lado menos avançado. A era aumenta a força em combate
  simulado (×1,1 / ×1,3 / ×1,5).

No teste, uma tribo com pontos de sobra e a opção ligada chegou à era espacial, conhecia 34 itens espaciais e fez
lanças de carga e armaduras catafractas com plastaço, componentes avançados e urânio.

**Oficinas** (`CommunityWorkshop`): o trabalho que sobra no dia vai para a oficina, e o progresso passa de um dia para
o outro, então uma peça que leva dias termina. O catálogo é lido das defs (mods de armas e roupas entram sozinhos):
armas e roupas com receita, mais remédio de ervas; tecido e cerveja no Medieval; remédio industrial e componente no
Industrial; componente avançado no Espacial. Nada acima da era da facção.

| | Vila | Capital |
|---|---|---|
| O que fabrica | Itens até Medieval, sem armadura: arcos, porretes, lanças, roupas simples, remédio de ervas, tecido, cerveja | Tudo da era, inclusive armas de fogo, armaduras, coletes, componentes, remédio industrial |
| Para quem arma | Os próprios moradores | A facção inteira |

Cada peça custa a **receita real** do jogo: `costList` e `costStuffCount` com o melhor material em estoque (um colete
à prova de balas leva 30 de tecido, 60 de aço e 1 componente). Bens sem receita, como tecido e cerveja, gastam
matéria-prima por 50% do valor. A prioridade é: armas para os desarmados; depois, alternando, troca de armas que
valem menos da metade da melhor que a oficina sabe fazer e (só na capital) armadura para quem luta sem, para que uma
era nova não deixe todos com fuzil novo e sem armadura; depois bens de comércio, até 200 de prata por pessoa. O tributo e a caravana levam à capital, além da matéria-prima, o tecido e os
componentes das vilas, e o abate dos animais rende couro.

**Armaduras**: como as armas, os moradores vestem do estoque o que couber sem tirar nada. No combate simulado, a
armadura afiada soma até 50% à força.

**Comerciantes**: bases com 12 pessoas, 8 trabalhadores, nível 1 e 500 de prata em bens têm 5% de chance por dia,
com intervalo de 30 dias, de mandar de 2 a 4 pessoas com até 25% do estoque de cada bem, no limite do peso. O
destino é um vizinho não hostil a até 40 tiles, ou a colônia do jogador a até 60. Entre IAs há permuta de mesmo
valor. Na colônia, entram como visitantes com um vendedor real; o que venderem ou comprarem volta ao estoque da base.

As caravanas do storyteller continuam vindo, pois são a fonte de itens que nenhuma base fabrica.

## Muralhas (`CommunityWalls`)

Definidas em **Gerenciar aldeia**. O perímetro é de `40 + 4 × moradia` células, então crescer abre brechas.

| Muralha | Material | Trabalho por célula | Defesa máxima |
|---|---|---|---|
| Paliçada | 5 de madeira | 200 ticks | +25% |
| Pedra | 5 de blocos locais | 1.000 ticks | +60% |

Ocupam até 40% do trabalho restante e entram na meta de coleta de materiais. Na batalha simulada, o bônus aumenta
a força da defesa e divide a dos atacantes; cada atacante derruba 2 células. A IA leva o bônus em conta ao escolher
alvos e constrói sozinha: paliçada no nível 1, pedra no nível 2.

## Capitais (`CommunityRank`)

Cada facção da IA tem uma capital. No mundo novo, ela é escolhida antes da geração fundadora, pela melhor terra,
e nasce com o dobro do limite de gente (14 em vez de 7, com o padrão de 12 por assentamento) e com a paliçada
completa. Em um save existente, vira capital a maior base,
que também recebe a paliçada uma única vez. Se a capital cair, a facção registra o equivalente a duas bases
perdidas na urgência, e a maior base restante assume, sem muralha de graça.

| | Vila | Regional | Capital |
|---|---|---|---|
| Nível máximo (moradias) | 3 (32) | 4 (40) | 6 (56) |
| Alcance de tributo e migração | — | 25 tiles | 40 tiles |
| Geração fundadora | ×1 | ×1,5 | ×2 |

**Cidades regionais**: onde as vilas de uma facção ficam fora do alcance da capital, a vila com mais vizinhas (pelo
menos 2 a até 25 tiles) e terra para ao menos 12 pessoas vira cidade regional, uma para cada 6 bases da facção, afastadas entre si. Num mundo novo isso
acontece antes da geração fundadora, e ela nasce com 1,5 vez a gente de uma vila (e, nos presets maiores, dois níveis
abaixo da capital); num mundo em andamento, a facção nomeia uma nova quando cresce ou perde uma. Ela funciona como uma
capital menor: recebe o tributo e os jovens das vilas no seu alcance, constrói antes de lotar (até o nível 4), fabrica
itens industriais para as vilas da sua região, pesquisa para a facção com 10% dos trabalhadores e manda o próprio
excedente para a capital a até 100 tiles. Não forma caravana própria. No mapa, tem uma coroa prateada menor. Uma cidade regional que cair abaixo de 5 pessoas
volta a ser vila, e outra assume a região (num mundo de teste, havia cidades regionais com 1 a 3 pessoas em terra
ruim). Medido
num mundo novo de 30%: 8 cidades regionais em 6 facções, e 71% das vilas no alcance de uma sede, contra 47% só com a
capital.

**Sedes planejadas**: vilas fora do alcance de qualquer sede, nenhuma delas boa para cidade regional, ficam por conta
própria. Quando houver pelo menos duas próximas entre si, a facção registra um pedido. Bases da facção a até 40 tiles
(escalado) que podem mandar colonos passam a ter 3 vezes a chance diária de fundar, e os colonos vão para o melhor
terreno a até 16 tiles do coração dessas vilas, com terra para pelo menos 12 pessoas. Sem terreno assim, ou se ninguém
atender o pedido em 60 dias, ele cai e a facção espera 30 dias para pedir de novo. A base nova nasce como sede
planejada: recebe tributo e migrantes da região como uma cidade regional, e constrói antes de lotar. Migrantes
apertados vão primeiro para ela, e vilas da região que estão bem (8+ pessoas, 70% da capacidade, 15 dias de comida)
mandam de vez em quando 1 ou 2 voluntários enquanto ela tiver casa vaga. Com 10 pessoas em terra para 12, vira cidade regional, mesmo acima do
limite de uma para cada 6 bases. Uma cidade só sobe com 10 pessoas e só cai abaixo de 5, então não fica subindo e
caindo.

**Tamanho do mundo** (`WorldScale`): planetas maiores têm o mesmo número de facções espalhadas por mais terra. Os
alcances de capital e cidade regional, o circuito da caravana, o abastecimento dos papéis e as distâncias dos
territórios crescem com a raiz da cobertura do planeta: iguais em 30%, cerca de 30% maiores em 50%, quase o dobro em
100%.

No mapa-múndi, com o zoom afastado, a capital tem uma coroa dourada no canto do ícone (`CapitalCrown`), que some com
o ícone ao aproximar. O nome da base não muda, então cartas e mensagens do jogo continuam iguais.

**Começo de um mundo novo** (opção do mod, só para mundos criados depois da escolha):

| | Escasso (padrão) | Povoado | Cheio |
|---|---|---|---|
| Vila: parte do limite por assentamento | 60% | 70% | 80% |
| Vila: parte do que a terra alimenta | 70% | 85% | 100% |
| Capital: vezes a gente de uma vila | 2 | 2,5 | 3 |
| Capital: nível inicial mínimo | — | 3 | 5 de 6 |

Medido com o núcleo do jogo: no Escasso, capitais com 15 e vilas com 7; no Cheio, capitais com cerca de 32, vilas
com 9 a 10 e o mundo ainda abaixo do limite. A capital antiga já começa recebendo, em média, a comida que falta à
sua terra; se as vilas não mantiverem esse envio, a média cai e ela encolhe.

- **Tributo**: as vilas dentro do alcance trabalham para ter 15 dias a mais de comida guardada. A cada 10 dias,
  mandam 2 carregadores com metade da comida que sobra além de 15 dias (só se a capital tiver menos de 40 dias) e as matérias-primas mais valiosas por peso, guardando o
  que precisam para construir e para a muralha. A comida recebida, em média móvel, aumenta a capacidade de quem a
  recebe: uma capital cresce além do que a própria terra alimenta.
- **Migração**: quem passa fome ou está acima da capacidade prefere ir à capital, se ela estiver no alcance. Além
  disso, vilas acima de 75% da capacidade (e com mais de 6 pessoas) têm 10% de chance por dia, a cada 15 dias, de
  mandar 1 ou 2 jovens, enquanto a capital tiver menos de 90% da capacidade. Uma vila nunca se esvazia para isso.
- **Oficinas**: toda base fabrica mais quanto mais gente tem, `1 + população / 25`, até ×3. Uma vila de 6 rende
  ×1,24; uma capital de 50, ×3.
- **Fundação**: a capital, por ser a maior, tende a fundar a maioria das bases novas, a até 25 tiles de caminhada.
  Isso forma um núcleo em volta dela.
- **Construção**: uma vila só sobe de nível quando está lotada ou com o dobro dos materiais. A capital constrói
  sempre que tem os materiais do próximo nível, com 50% do trabalho que sobra, antes de lotar: moradia sobrando para
  receber migrantes, e os níveis que a pesquisa pede (3 para a industrial, 5 para a espacial). Num mundo criado antes
  disso, as capitais ficavam no nível 1 com 5 a 12 pessoas, e os reinos medievais não pesquisavam.

## Territórios (`FactionHomelands`)

Opção ligada por padrão, só na criação do mundo. Um patch em `TileFinder.RandomSettlementTileFor`: a primeira base
de cada facção sai onde o jogo escolher; das seguintes, 75% vão para um tile a 10 a 24 tiles de caminhada de uma
base já existente da facção (válido para assentamento, bioma permitido, a 5 tiles de qualquer base e a 10 das da
própria facção, para não dividirem a terra). As outras 25% ficam onde o jogo as colocaria: postos distantes.
(A primeira versão usava 8 a 20 tiles e 20% de postos, e deixava núcleos apertados demais.)
O Faction Territories não mexe nesse ponto; ele só desenha territórios a partir das posições. Facções com títulos
reais, como o Império, ficam de fora: mantêm postos espalhados pelo planeta como no vanilla (17 bases a 38 tiles em
média da mais próxima, num mundo de teste).

| Mundo novo (núcleo do jogo) | Desligado (vanilla) | Ligado |
|---|---|---|
| Vizinha mais próxima é da mesma facção | 18 de 98 | 53 a 68 de cerca de 100 |
| Distância média até a base irmã mais próxima | 35 tiles | 14 a 17 tiles |
| Vilas no alcance da capital | 11 de 85 | 45 a 57 de cerca de 90 |
| Tributos nos primeiros dias | 2 em 8 dias | 33 em 3 dias |
| Terra habitável a mais de 15 tiles de qualquer base | 39% | 44% (versão de 10 a 24 tiles) |

A versão atual (10 a 24 tiles, 25% de postos) mediu: vizinha da mesma facção para 55 de 100 bases, 18 tiles até a
base irmã e 50 de 87 vilas no alcance da capital. O vazio do mapa vem quase todo da quantidade de bases, não do
agrupamento: mesmo o vanilla deixa 39% da terra habitável longe de qualquer base. Para um mundo mais cheio, escolha
uma população do planeta maior na criação do mundo.

## Papéis das vilas (`CommunityRole`)

Cada vila que não é capital tem um papel. A facção revê os papéis uma vez por mês (cada facção no seu dia).

| Papel | O que muda |
|---|---|
| Celeiro | Planta 2× o que plantaria, com teto de 6% da terra arável (3% nas outras); coleta pouco material |
| Pasto | Doma qualquer animal de rebanho que pasta (não só de carga), com chance de 30% ao dia, e cria até 1,5 animal por trabalhador; o excedente vira carne e couro |
| Mina | 90% do tempo de coleta em minério e 15% em pedra (que é barata), meta de estoque 6×; planta 40% do normal; sem minério em casa, manda expedições |
| Madeireira | 90% do tempo de coleta em madeira, meta 6×; planta 40% do normal |
| Comum | Como antes: se vira sozinha |

**Decisão**: cada facção decide os papéis assim que o mundo começa, e depois revê uma vez por mês. Primeiro o que falta. Comida abaixo da reserva de inverno da facção pesa 1,6 nos celeiros e 1,3 nos
pastos; pouco minério (menos de 30 de prata em matéria-prima por pessoa) pesa 1,5 nas minas; pouca madeira (menos de
20 por pessoa) pesa 1,5 nas madeireiras. Depois, o que a terra rende: cada vila recebe uma nota por papel, relativa
à melhor da facção (terra que alimenta além da população, pasto com rebanho, valor de minério, árvores), e fica com
o melhor papel acima de 0,6. A pedra não conta para mina: uma pedreira de blocos baratos não vale uma mina, e a vila
precisa de pelo menos 1.500 de prata em minério no chão. No máximo um quarto das vilas vira celeiro ou pasto (as de
melhor terra); as demais com boa nota de lavoura ficam comuns. Minas e madeireiras precisam de um celeiro ou pasto da
facção a até 30 tiles, e no máximo metade das vilas se especializa. Uma vila só troca de papel depois de 30 dias nele, e só por um 30%
melhor.

**Abastecimento**: celeiros e pastos com sobra além da própria reserva mandam, a cada 10 dias, 2 carregadores com até
60% dessa sobra para a mina ou madeireira mais necessitada a até 30 tiles, abaixo de 25 dias de comida. Na entrega, a
mina paga em minério e madeira pelo valor da comida, e os carregadores levam isso de volta.

**Segurança**: uma mina ou madeireira com menos de 10 dias de comida volta a se esforçar por comida como uma vila
comum, até se recuperar. Depender de outras é um ponto fraco, nunca uma fome.

**Rota de abastecimento do jogador**: **Rota de abastecimento** numa aldeia sua escolhe uma colônia ou outra aldeia
sua a até 40 tiles; a cada 10 dias, 2 carregadores levam a comida acima da reserva dela. **Parar abastecimento**
cancela.

## Armas (`CommunityArms`)

Todo dia, cada base da IA entrega as armas do estoque a quem pode lutar: primeiro aos desarmados, depois a quem
tem a pior, se a nova valer pelo menos 20% mais. A arma vai para a mão de um pawn real (aparece nos defensores do
mapa) e a velha volta ao estoque. Lâminas vinculadas não são trocadas. Sem isso, as armas das oficinas só serviam
para vender, e quem nasce no mundo cresce desarmado: no combate simulado, desarmado vale 30%.

## Caravana da facção (`FactionCaravan`)

Uma capital de pelo menos 15 pessoas, com a tripulação mais 5 trabalhadores, forma uma caravana permanente de 3 a 5
combatentes, de `2 + população / 15`, nunca mais que um quinto da população. Se a capital cair abaixo de 10 pessoas,
a caravana, ao voltar, se desfaz e a tripulação volta a morar nela; só se forma de novo com 15. Num mundo antigo,
uma capital de 10 caiu para 5 ao formar a caravana. Ela vive na estrada:

- **Só onde há aonde ir**: sem nenhuma vila ou aliado ao alcance, a caravana não se forma; se as paradas sumirem, a
  tripulação volta a morar na capital.
- **Saída da capital**: leva as armas que faltam aos desarmados das vilas da rota, mais 2 de sobra, e o remédio que
  falta a elas, do que a capital não usa, no limite do peso das pessoas e dos animais de carga.
- **Circuito**: até 6 paradas a até 40 tiles da capital, sempre a mais próxima a seguir: vilas da facção e bases de
  facções com acordo comercial ou aliança.
- **Em cada vila**: a tripulação se arma primeiro com a carga; depois deixa armas para os desarmados e remédio até
  meio por pessoa, a vila se arma, e a caravana recolhe a comida e a matéria-prima que sobram, pelas mesmas regras do
  tributo. Com 10% de chance, um tripulante fica numa vila abaixo de 60% da capacidade.
- **Em aliados**: permuta de mesmo valor, como os comerciantes.
- **Volta**: ao fim do circuito ou com 85% do peso; entrega tudo à capital, escolhe armas antes de todos, repõe
  tripulação e animais e descansa 3 dias.
- Se for destruída, a capital só forma outra depois de 15 dias. O tributo das vilas continua existindo à parte.

## Animais (`CommunityHerd`)

Os animais são pawns reais. As bases da IA domam animais de carga da fauna selvagem do próprio bioma (gasta um animal
selvagem do tile e `3000 / (1 − selvageria)` ticks de trabalho), primeiro o sexo que falta, até 2 por vila e 6 na
capital. Cada animal custa 300 ticks de cuidado por dia, tirados do mesmo orçamento da lavoura, mineração e oficinas;
sem cuidado não procriam e às vezes um foge. Fêmeas adultas com um macho da espécie têm uma cria a cada
`gestação × 2` dias (ou postura de ovos), no ritmo do jogo. Pastam na estação de crescimento; no frio comem do
estoque. O rebanho fica em até meio animal por trabalhador; o excesso, ou os animais quando falta comida, viram carne.
A caravana leva os animais de carga que sobram além de um casal de cada espécie.

## Estradas (`FactionRoads`)

Opção ligada por padrão. Estradas nascem do movimento real: cada viagem de tributo, suprimento, comerciante,
contrato, migração e parada da caravana entre duas comunidades fica registrada por 30 dias.

**Quando uma vila constrói**, nesta ordem de prioridade: sobreviver vem antes (sem fome, 20 dias de comida, urgência
abaixo de 0,3); crescer vem antes (não constrói enquanto puder fundar uma base em breve, a menos que a última busca
por local tenha falhado nos últimos 10 dias); e precisa sobrar gente (turma de 3 e pelo menos 4 trabalhadores em casa),
com 20 dias entre obras. A rota escolhida é a mais movimentada que ainda não tem a estrada que mereceu:

| Viagens em 30 dias | Estrada | Trabalho por trecho (terreno plano) |
|---|---|---|
| 3 | Trilha | 12.600 ticks (2 dias de uma pessoa) |
| 7,5 | Estrada de terra | 25.000 ticks |
| 15, com 200 de pedra em estoque | Estrada de pedra | 50.000 ticks + 25 blocos |

O trabalho por trecho é multiplicado pela dificuldade do terreno. A turma é um bando real: caminha até o primeiro
trecho que falta, trabalha, grava o trecho com `WorldGrid.OverlayRoad` e segue, até 8 trechos por viagem, e volta. As
estradas são as do jogo (`DirtPath`, `DirtRoad`, `StoneRoad`), então o Roads of the Rim e o caminho dos bandos as
usam sem nada a mais. O mapa é redesenhado uma vez por dia.

- **Uma turma por rota**: se já há turma trabalhando entre duas comunidades, em qualquer sentido, a outra ponta não
  manda a sua.
- **Mesmo caminho dos dois lados**: o caminho entre dois lugares é sempre calculado do tile de menor número para o
  de maior, e cada turma o percorre a partir da sua ponta. As duas pontas constroem os mesmos tiles, sem estradas
  paralelas. Trechos que já têm estrada igual ou melhor são pulados, e o caminho do jogo prefere estradas prontas.
- **Pedido do jogador** (sem precisar de outro mod): **Construir estrada** numa aldeia sua escolhe um destino a até
  40 tiles (sua colônia, outra aldeia ou base amiga) e o tipo, mostrando trechos que faltam e dias estimados. A
  aldeia manda turmas de 2 moradores, uma por vez, até terminar; a estrada de pedra gasta 25 blocos por trecho do
  estoque da aldeia e espera quando acabam. **Parar estrada** cancela. As aldeias do jogador não constroem sozinhas.

## Temperamento (`Temperament`)

Cada facção tem um temperamento lido do tipo dela, que multiplica as chances das mesmas regras. Cada número varia
±15% por facção, com semente fixa, então duas tribos do mesmo mundo agem diferente.

| Tipo | Expansão | Guerra | Estradas | Comércio |
|---|---|---|---|---|
| Saqueadores (piratas, inimigos permanentes) | 0,7 | 1,6 | 0,2 | 0,4 |
| Imperial (facções com títulos reais) | 0,8 | 1,0 | 1,5 | 1,2 |
| Tribal (era neolítica na def) | 1,3 | 1,1 | 0,5 | 0,8 |
| Feudal (era medieval na def) | 1,1 | 1,2 | 1,0 | 1,0 |
| Civil (industrial ou acima) | 1,0 | 0,7 | 1,3 | 1,3 |

Expansão multiplica a chance diária de fundar base; guerra, a de atacar; comércio, a de mandar comerciantes; estradas
dividem o intervalo entre obras e as viagens exigidas. O Censo mostra o temperamento de cada facção.

## Estatísticas do mundo (`WorldStats`)

Opção desligada por padrão. No fim de cada dia de jogo, grava uma linha por facção em
`RimCiv/stats-<semente>-demography.csv`, na pasta de dados do jogo (ao lado de `Saves`). Colunas de retrato: bases, população,
adultos, crianças, combatentes, armados, com armadura, consumo e estoque de comida, dias de comida, bases com fome,
riqueza, animais, população, nível e construção da capital, comida importada, era, pesquisa do dia e total,
temperamento. Contadores do dia: nascimentos, mortes (e em batalha), comida produzida, madeira, pedra, valor de
minério, itens feitos e valor, armas de fogo, armaduras, armas e armaduras distribuídas, tributos (enviados, comida,
bens), paradas e entregas da caravana, comerciantes, permutas, guerras, batalhas, ataques ao jogador, bases fundadas e
abandonadas, trechos de estrada, animais domados, nascidos e abatidos. Recarregar um save grava os mesmos dias de novo
com outro código de sessão; a análise usa a sessão mais recente de cada dia.

## Cerco em ondas (`SiegeWaves`)

Ao atacar uma base, no máximo 40 pessoas lutam ao mesmo tempo, contando os atacantes humanos da caravana. A
primeira onda completa esse número (no mínimo 10); quem pode lutar e ficou de fora espera lá dentro. Quando os
defensores no campo caem para metade das vagas, sai a próxima onda, com intervalo mínimo de meia hora. Derrotar
quem está no campo não conquista a base enquanto houver reserva: a próxima onda sai na hora. Ninguém é criado;
cada onda são moradores reais, e os sobreviventes voltam para casa.

## Diplomacia

Tratados são dados (`TreatyDef`), ligados por flags. O ramo "Diplomacia" (`Negotiation`) abre de quatro formas, para
que uma tribo não dependa de tecnologia:

- **Console de comunicação**: negocia à distância, com o colono que o usa.
- **Caravana**: "Negociar em X" no menu do assentamento, ou o botão Diplomacia para quem já está lá. Fala o colono
  de melhor Social da caravana.
- **Visitantes**: clicar com o botão direito em qualquer membro de um grupo de visita ou de comércio.
- **Emissário**: "Enviar emissário a X" numa base hostil, com boa vontade de pelo menos -80. A chance de prisão vai
  de 15% perto de 0 a 50% em -80. Preso, tudo fica lá: as pessoas entram em Capturados, os animais no rebanho e os
  bens stackáveis no estoque deles. Ouvido, abre o mesmo ramo, em que só o pacto e os resgates estão ao alcance.

**Pagamento** (`Purse`, `Dialog_Pay`): prata ou bens stackáveis pelo valor de mercado, sem farol orbital. A caravana
paga com o que carrega. Nas outras formas, com o que há no mapa, exceto itens proibidos ou em área não revelada.
Não há troco, e o pagamento vai para o estoque real da base que recebeu. Itens não stackáveis não entram porque o
estoque conta por `ThingDef` e perderia qualidade e material.

| Tratado | Boa vontade | Duração | Efeito |
|---|---|---|---|
| Não agressão | -80 | 60 dias | Encerra hostilidades, bloqueia raids e guerra. Só entre facções em guerra: em paz não faria nada, e é desfeito se elas ficarem hostis |
| Reconhecimento de fronteiras | 0 | permanente | Fundar perto deixa de custar boa vontade |
| Acordo comercial | 10 | 120 dias | Contratos de entrega, envio de comida contra a fome |
| Acordo de migração | 20 | 120 dias | Permite pedir imigrantes reais |
| Aliança defensiva | 60 | permanente | Aliado envia combatentes quando um bando parte contra sua colônia ou aldeia |

**Contratos de entrega** (`TradeContract`): com o acordo comercial ativo, o jogador escolhe bem, quantidade,
intervalo de 10 a 60 dias, pagamento e destino, colônia ou aldeia. O preço é o valor de mercado + 25%, em prata
ou outro bem. Um comboio real sai da base parceira mais abastecida a até 70 tiles, com até 4 carregadores, e só
leva o que existe no estoque (comida só acima de 20 dias de reserva) e o que aguenta carregar. O pagamento acontece
na chegada e volta para o estoque do parceiro; o que não foi pago volta também. O contrato acaba com o acordo,
com hostilidade ou se o destino deixar de existir.

**Urgência** (`Pressure`, `PactTerms`): cada facção lembra por 30 dias as batalhas que sofreu. A urgência vai de 0 a 1
e soma frentes de guerra (1 inimigo 0,1; 2 inimigos 0,35; 3 ou mais 0,6, contando também bandos marchando contra
ela), perdas (até 0,6 ao perder um terço da população) e bases caídas (0,2 cada, até 0,4). É recalculada a cada 5
dias e no dia seguinte a uma batalha. Os valores valem para quem pedir primeiro, jogador ou facção:

- **Preço**: `custo × (1 - 2 × urgência)`. Cheio em 0, de graça em 0,5, e a partir daí a facção paga, até o custo
  cheio, limitado à prata da sua base mais rica. O Social do negociador melhora o valor nos dois sentidos.
- **Boa vontade exigida**: cai até 40 pontos.
- **Risco do emissário**: multiplicado por `1 - urgência`.
- **Oferta**: em 0,5 ou mais, a facção manda uma carta válida por 5 dias, com intervalo de 20 dias entre ofertas.
  Hostil propõe não agressão; quem não é hostil propõe aliança se alcançar a boa vontade, senão não agressão.
- **Pagamento**: uma pessoa real sai com a prata do estoque e caminha até a colônia ou aldeia.

Entre IAs, a mais pressionada do par aumenta a chance de assinar e aceita boa vontade menor.

As facções da IA também assinam entre si, e fronteiras próximas desgastam a relação ao longo do tempo.
Facções `permanentEnemy` não negociam.

## Compatibilidade

Análise feita sobre o código descompilado.

**Economics & Demography (`helldan.economicsdemography`): incompatível.** Marcado em `incompatibleWith`.

- Guarda população como número por facção, com adultos, crianças e idosos.
- Cria `Settlement` direto (`WorldPopulationManager`). O RimCiv veria uma base vazia e geraria moradores do
  nada, quebrando a regra de ouro.
- Acrescenta civis gerados ao mapa de cada base (`Patch_SettlementCivilianSpawning`), somando aos moradores reais.
- Patcheia `IncidentWorker_Raid.TryExecuteWorker`, e o RimCiv intercepta raids antes. A contabilidade do estoque
  dele perderia esses raids.
- Patcheia `Pawn.Kill`, `PawnGenerator` e `WorldObject.Destroy`, e a população numérica dele se afastaria da real.

**Rim War: incompatível.** Os dois controlam bases e bandos.

**RimPacts (`wowgag.RimPacts`): sobreposição, não testado junto.** Patcheia `FactionDialogFor`,
`IncidentWorker_RaidEnemy.TryExecuteWorker` e `TryResolveRaidFaction`, e tem tratados próprios.

**Faction Territories and Vassalage e Vanilla Outposts**: rodaram na lista de 63 mods sem erros do RimCiv.

## Ideias aproveitadas e a aproveitar

Já no mod: estoque real saqueável (E&D), carta com os motivos da fome.

Da leitura de E&D e RimPacts, ainda por fazer:

- **Confiança** separada da boa vontade, que libera tratados e cai ao rompê-los (RimPacts).
- **Renovação automática** e aviso antes do tratado vencer (RimPacts).
- **Cessar-fogo caro, reparações, direito de passagem e tributo** (RimPacts).
- **Caravanas do storyteller com o estoque real da base**, em vez de geradas (E&D).
- **Deserção**: moradores insatisfeitos migram para vizinhos melhores, inclusive de outra facção (E&D).
- **Idosos como dependentes** no trabalho e **sequestro** por piratas (E&D).
- **Motivos de guerra** (casus belli) do RimCiv antigo.

## Limitações conhecidas

- Caravanas de comércio e visitantes que o storyteller manda ainda são gerados do nada. O acordo comercial
  não usa mais esse evento, mas é a maior brecha restante na regra de ouro.
- A IA só acumula madeira, pedra, minérios e comida, então contratos não oferecem remédios nem manufaturados.
- Pagamento só usa itens não proibidos do mapa de destino. A prata inicial do cenário vem proibida.
- Bandos ignoram caravanas do jogador; não há interceptação.
- Não existe ferimento fora do mapa: quem luta sem o jogador ver morre ou sai intacto.
- As necessidades e o humor dos moradores ficam congelados; só idade e registros avançam.
- Mundos com muitas bases recebem poucos moradores por base para respeitar o limite global.
- O saque gerado pelo vanilla em uma base atacada ainda vem somado ao estoque real.
- Os estoques da IA ficam altos: de 30 a 60 mil de prata em bens por facção.
- Em lista grande, a duração da simulação não foi medida na versão final.
- Só ataques de facções vizinhas (`WageWar`) chegam às aldeias. O storyteller ainda mira apenas colônias com mapa.
- Só soldados entram no mapa real; os demais moradores ficam fora da luta.
- Muralhas só valem em batalha simulada: o mapa de um ataque do jogador e a batalha real em aldeia não mostram muros.
- O equipamento muda pelas armas e armaduras que as oficinas fazem e distribuem, não direto pela era.
- Oficinas são só da IA. Aldeias do jogador não fabricam.
- Se os inimigos fugirem com colonos caídos e ninguém de pé no mapa, o jogo ainda pode registrar um erro sem efeito
  ao tentar comemorar a vitória (`CaravansBattlefield`).
- Animais roubados ficam guardados na base. As aldeias do jogador não domam nem criam animais; só as bases da IA.
- A frequência de ataques a aldeias não foi equilibrada, e exércitos maiores ainda não rodaram por muitos dias.

## Estado dos testes

Última rodada: 60 dias de jogo com Core e todas as DLCs, em pasta de dados isolada.

Verificado:

- Auditoria certa em toda medição: 876 criados - 78 mortos + entradas e saídas = 798 pessoas.
- O save recarrega com as mesmas 798 pessoas.
- Economia da IA: 22 colonos saíram e 22 bases foram fundadas, 11 guerras, 5 saques, 4 abandonos, 5 tratados.
- Terra: em 56 dias, a aldeia da floresta chegou ao nível 3. A do deserto produziu 2,8 dos 8 de comida
  necessários e caiu de 5 para 2 pessoas. A da tundra viveu de caça e pesca.
- Comboios e expedições rodaram e levaram só o que o peso permite; a carta de fome apareceu.
- Um ataque cria no mapa o estoque real da base, e os moradores viram defensores.
- Lista de 63 mods na versão final: 2 dias e recarga do save sem erros do RimCiv. Avisos vistos vêm de outros mods:
  `TM_Plant` no início de mapas, e listas de Vanilla Traits e Highmate que apontam para pawns que não existem mais.
- Defesa em testes de 1 e 4 dias: marcha, carta, aliado enviado, aldeia saqueada numa rodada e defendida em outra,
  uso de remédio, batalha em mapa real com o fechamento do mapa, volta dos atacantes e auditoria certa.
- Exército em teste de 4 dias: uma facção de 14 bases juntou 14 combatentes de 6 bases, contra 5 de uma só.
- Expansão: metas variadas entre 5 facções, cálculo de 65 a 286 ms por escolha.
- Contrato para colônia: 40 de madeira entregues, 60 de prata pagos e levados de volta, contrato preservado no save.
- Comerciante: chegou à colônia como pessoa real, com o estoque da base à venda por cerca de 12 horas, e voltou
  devolvendo o que não vendeu ao estoque. Permuta entre IAs executada.
- Muralhas: paliçada subiu 36% em 3 dias numa aldeia de 5, limitada pela madeira disponível. Bônus de 1,25 ao concluir.
- Era: facção neolítica passou a medieval ao somar aprendizado, com oficinas gerando bens em poucos dias.
- Batalha perdida: capturado e animal levados, aldeia saqueada depois, resgate de 175 de prata no estoque do captor,
  sequestro de raid comum registrado em base, e invasão libertando o preso.
- Diplomacia presencial, chamada pelo código: caravana pagou 1410 de prata por um pacto, que foi para o estoque da
  base. Emissário recusado em -100, aceito em -80 e preso com pessoa, animal e prata. Conversa com visitante abriu.
  Na lista real de 63 mods, com o RimCiv em 8º: 1 dia e recarga com 749 pessoas, sem erros do RimCiv.

- Urgência, com batalhas injetadas pelo teste: pacto de 1500 caiu para 1200 com uma guerra e 450 com duas. Com três e
  perdas, a facção ofereceu o pacto e pagou 1500, que chegaram à colônia por um portador real. Aliança pediu 20 de boa
  vontade em vez de 60, e a oferta sobreviveu à recarga.
- Raids só do mundo, com a opção ligada: raid humana do storyteller bloqueada, ataque do mundo enviado, infestação
  evitada durante a guerra com alívio em 100%. Em 6 dias com intervalo de 3, houve 1 ataque espontâneo. Lista de 63 mods
  e recarga sem erros do RimCiv.

Não verificado:

- Ritmo de ataques com o intervalo padrão de 15 dias em partida longa, e se mecanoides passam pela opção.
- Rodada de 6 dias sem mods: auditoria sobrou 1 depois de uma aldeia saqueada, e 28 avisos de `discarded thing` com 4
  nomes. A recarga não teve referência quebrada, e só `PopulationFactory` cria pessoas, mas a pessoa e o dono da
  referência não foram identificados.

- Urgência surgindo de guerras naturais entre IAs, e a frequência das ofertas em uma partida longa. Mortes em ataques
  do jogador ao mapa de uma base contam como guerra, mas não como perdas.
- Os cliques da diplomacia presencial feitos por uma pessoa, inclusive pagar com bens em vez de prata, e uma caravana
  salva no meio da viagem de negociação.

- Janelas usadas por uma pessoa: Gerenciar aldeia, Exército, Definir guarnição, Estacionar aqui, Evacuar, censo,
  abas e o ramo Diplomacia.
- Um jogador comandando a batalha real, e a chegada de aliados de guarda a tempo de lutar.
- Comprar e vender de fato pela tela de comércio com um comerciante real, e muralhas de pedra construídas por inteiro.
- Janela de contratos, contrato com destino em aldeia, entrega com pagamento parcial, e colonos chegando a um local
  escolhido pela nova nota.
- **Entregar suprimentos** por caravana e por cápsula. Só `ReceiveSupplies` foi exercitado.
- Raid contra uma colônia viva, texto em português dentro do jogo, jogo sem Biotech.
- Instalar em um save existente e equilíbrio além de 60 dias.

Aviso conhecido: ao carregar o save de teste, 31 pawns adultos recebem ideologia reserva do jogo. 17 são dos
colonos de teste da facção do jogador; os outros 14 não foram identificados com certeza.

## Desempenho

Medido com 63 mods em 5 dias de jogo, com cerca de 100 assentamentos e 650 moradores: o RimCiv custa 0,036 ms por
tick, 4,3% de um tick do teste, cuja colônia é quase vazia. A simulação diária das comunidades custa 0,14%.

A simulação fica na thread principal de propósito. Ela mexe em pawns, `Rand` e objetos do mundo, que não aceitam
acesso por outra thread, e o que seria seguro mover é menos de 0,1% do tick. O custo que sobra são picos raros: até
118 ms dentro de `DoDailyWork`, de causa não identificada, e até 46 ms em buscas de rota longas.

## Próximos passos

1. Caravanas do storyteller reais, saindo de uma base e voltando.
2. Bandos interceptando caravanas do jogador, e o jogador interceptando bandos.
3. Ferimentos e cura fora do mapa.
4. Mais diplomacia: casamentos entre facções, embaixadores, tributo e vassalagem.
5. Conquista: tomar uma base em vez de destruí-la.

## Como testar

```powershell
.\tools\selftest.ps1 -RimWorldDir C:\Games\RimWorld -Days 30
```

`-rimcivshot` (com `-quicktest`) cria um mundo, centraliza uma capital no mapa-múndi com o zoom afastado, salva
`world_shot.png` na pasta de dados e fecha: serve para conferir o que se vê no mapa.

O autoteste roda dentro do jogo real, em uma pasta de dados descartável, e escreve os resultados em
`rimciv_selftest.txt`. O script fecha o jogo se passar do limite (3 minutos mais 1 por dia de jogo, ou
`-TimeoutMinutes`). O tempo depende do mundo e do computador. Na auditoria, `população inicial + criados + entradas - mortos - saídas` precisa ser igual a todo mundo
que existe em comunidades, bandos e fora de casa. Para observar sem cenários forçados, use `-Observe`.
Consulte o [guia de compilação, instalação e recarga](AI-TEST-1.7.md).
