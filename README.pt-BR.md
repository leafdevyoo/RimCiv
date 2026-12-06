# RimCiv

*Um mundo vivo para RimWorld 1.6, feito de gente de verdade.*

[English](README.md)

Cada assentamento do mapa-múndi é uma comunidade de pawns reais e individuais. Eles plantam a terra onde vivem,
caçam, mineram, casam, têm filhos, envelhecem e morrem. As facções fundam vilas mandando gente que caminha até lá,
alimentam uma capital, armam seus combatentes com as próprias oficinas, assinam tratados, fazem guerra e comerciam
por estradas que você vê.

Tudo parte de uma regra:

> **Toda pessoa no mundo é um pawn real. Gente só aparece por nascimento, ou como geração fundadora de um mundo
> que já existia antes do mod. Sair de um lugar significa deixar de estar lá.**

Mods como o Rim War fazem as bases crescerem com pontos e dinheiro. O RimCiv não: uma vila de 7 pessoas são 7
pawns que você pode conhecer, enfrentar, resgatar ou recrutar, e ela só cresce se a terra alimentar mais gente.

## Teste da comunidade

O começo é dedicado à economia: cada pessoa que sai para guerrear deixa de trabalhar na vila. A diplomacia e as disputas de território ganham mais espaço do meio para o fim da campanha, conforme as facções conseguem abastecer expedições. Desenvolvo o RimCiv sozinho e gostaria de saber como esse ritmo funciona em outros mundos. Em que ano a primeira vizinha virou uma rival de verdade? Se o começo ficou parado demais ou uma capital caiu fácil demais, contem o que aconteceu, o ano e quais mods estavam ativos.

Extraia o ZIP na pasta `Mods` do RimWorld. Confira se o caminho ficou `Mods/RimCiv/About/About.xml`. Ative Harmony antes de RimCiv e mantenha uma única cópia do mod ativa. Para experimentar numa campanha em andamento, carregue uma cópia do save. A remoção durante a campanha não é suportada.

Abra o Censo e anote o nome da capital de uma facção vizinha. Volte depois de um inverno para ver como mudaram a população, os estoques e as rotas. Esta compilação é para RimWorld 1.6; o teste em partida das mudanças recentes está em andamento.

## O que o mod faz

### Comunidades

- **Moradores reais.** Cada base da IA guarda seus moradores como pawns reais, fora da lista de pawns do mundo, e
  os atualiza uma vez por dia. Por isso custam quase nada por tick.
- **A terra decide.** Cada tile é lido com as defs do próprio jogo: solo, melhor cultivo, estação de crescimento,
  fauna, coleta, pesca (com Odyssey), pedra e minérios. Plantas, biomas e minérios de outros mods entram sozinhos.
  As jazidas se esgotam.
- **Um dia de trabalho.** Os trabalhadores gastam ticks reais de trabalho em colheita, comida, plantio, rebanho,
  muralhas, construção, coleta e oficina. A lavoura leva tempo para crescer e a geada a mata.
- **Demografia.** Casais, nascimentos de pais reais (com sobrenome, xenotipo e ideologia herdados), mortes por
  idade, fome e ferimentos. O limite do mundo cresce com o número de assentamentos.
- **Aldeias.** Funde sua própria aldeia a partir de uma caravana. Defina foco, remessas, muralhas e guarnição,
  mantenha-a alimentada e defenda-a quando um bando marchar contra ela.

### Facções

- **Cidades regionais.** Onde as vilas de uma facção ficam fora do alcance da capital, a vila mais bem situada vira
  cidade regional: recebe o tributo e a gente da região, cresce, fabrica itens industriais para as suas vilas,
  pesquisa e manda o próprio excedente para a capital. Onde vilas distantes não têm nenhuma vila apta a liderá-las, a
  facção funda uma base em terra boa no meio delas para virar a cidade regional. Os alcances crescem com o tamanho do
  planeta.
- **Capitais.** Cada facção da IA tem uma. As vilas a até 40 tiles mandam tributo (comida, matéria-prima, tecido e
  componentes) com carregadores reais, e mandam os jovens que sobram. Ela cresce além do que a própria terra
  alimenta, alcança níveis mais altos e começa com paliçada. Perdê-la dói.
- **Oficinas por era e por porte.** Qualquer vila faz arcos, porretes, lanças e roupas simples. Armas de fogo,
  armaduras, coletes e componentes exigem uma capital e a era da facção, e custam a receita real (um colete à
  prova de balas leva tecido, aço e um componente). Equipamento espacial exige uma capital avançada.
- **Pesquisa.** As capitais pesquisam a mesma árvore que você, no ritmo de um colono: seus melhores pesquisadores
  trabalham o dia todo na bancada, e a era seguinte custa o que custam seus projetos, inclusive os de mods. A
  pesquisa industrial exige capital de nível 3, e a espacial, nível 5. Uma facção grande e bem organizada sobe mais
  rápido que uma espalhada, e nada espera por você.
- **Era espacial para todos** (opção, ligada por padrão). Qualquer facção, até uma tribo, continua aprendendo
  como você e pode chegar à era espacial, fabricando na capital armas de carga, armaduras motorizadas e equipamento
  imperial, com plastaço e componentes avançados.
- **Gente armada.** As bases entregam as armas e armaduras guardadas a quem pode lutar e trocam armas muito
  inferiores ao que a oficina sabe fazer. O equipamento aparece nos defensores quando você ataca.
- **Caravana da facção.** Cada capital mantém uma caravana permanente que percorre suas vilas e aliados, entrega
  armas, armaduras e remédios, recolhe o excedente para a capital e comercia com os amigos. A tripulação é armada
  primeiro.
- **Animais.** Rebanhos de animais reais, domados da fauna do próprio tile e criados no ritmo do jogo. Custam
  mão de obra, pastam no verão, comem do estoque no inverno, carregam a caravana e viram carne e couro.
- **Comida e comércio.** Os agricultores planejam o inverno: plantam para comer na estação de crescimento e encher
  o estoque para os meses magros, e terra fértil produz a mais. Vilas com sobra mandam comerciantes a lugares amigos
  com pouca comida, e voltam com couro, minério ou o que esses lugares produzem.
- **Papéis das vilas.** Todo mês a facção dá papéis às suas vilas pelo que falta e pelo que a terra de cada uma rende
  mais: celeiros plantam muito além do que comem, pastos criam rebanhos para carne e couro, minas e madeireiras
  trabalham minério e madeira e são alimentadas pelos celeiros, pagando com o que produzem. Uma especializada que fica
  sem comida volta a se sustentar até se recuperar. Suas aldeias podem ter rotas de abastecimento entre si.
- **Expansão.** As facções escolhem onde fundar pelo que lhes falta (comida, minério, terra, fronteira) e mandam
  colonos que caminham até lá e só ficam se conseguirem viver até a primeira colheita.
- **Estradas.** As estradas nascem do movimento real. As vilas mandam pequenas turmas de gente real para construir
  as rotas mais usadas, um trecho por vez, depois de cuidar de comida, defesa e novas bases: primeiro trilhas,
  depois estradas de terra, e de pedra onde o movimento é grande. São as estradas do próprio jogo, então caravanas,
  exércitos e mods de estrada as usam. Você também pode mandar uma aldeia sua construir uma estrada até sua
  colônia, outra aldeia ou uma base amiga, sem precisar de outro mod: os moradores saem em turmas até terminar.
- **Temperamento.** Saqueadores, impérios, tribos, reinos feudais e forasteiros civilizados pesam de forma
  diferente expansão, guerra, estradas e comércio, e cada facção varia um pouco do seu tipo, então nenhum mundo
  cresce igual.
- **Territórios** (mundos novos). A maioria das bases de uma facção nasce a 8 a 20 tiles umas das outras, com
  alguns postos distantes, então as facções ocupam regiões com fronteiras em vez de ficarem espalhadas. O Império mantém
  seus postos espalhados pelo planeta, como no jogo base.

### Guerra

- **Bandos reais.** Uma facção ataca com combatentes da base e das vizinhas, que se reúnem, marcham pelo mapa e
  lutam. As baixas são mortes dos pawns envolvidos.
- **Raids vêm de algum lugar.** A raid do storyteller vira um bando real que sai da base hostil mais próxima.
  Opcionalmente, o storyteller deixa de mandar raids humanas e só o mundo simulado ataca, enquanto as outras
  ameaças diminuem quando você já está em guerra.
- **Atacar uma base** é enfrentar quem mora lá, em ondas: no máximo 40 lutam ao mesmo tempo (contando os
  atacantes), e os demais saem conforme a linha cai. O estoque real dela está no mapa.
- **Capturados.** Colonos levados numa batalha perdida ficam presos numa base real. Pague o resgate ou vá buscá-los.

### Diplomacia

- **Tratados**: não agressão (só para encerrar uma guerra: em paz não faria nada), reconhecimento de fronteiras, acordo comercial (com contratos de entrega), acordo de
  migração (pedir imigrantes) e aliança defensiva.
- **Sem console de comunicação.** Negocie por caravana, com visitantes ou mandando um emissário a uma base
  hostil. Pague em prata ou em bens empilháveis.
- **Urgência.** Facções em várias guerras, perdendo gente ou bases, aceitam negociar antes, com termos piores, e
  podem oferecer paz ou aliança por conta própria, até pagando por isso.

### Interface

- Aba **Censo** (barra inferior): cada facção, sua população, bases, comida, riqueza, era e capital, os tratados em
  vigor e uma crônica do que aconteceu no mundo.
- Aba **Exército**: quem marcha contra suas aldeias, e as pessoas, soldados, comida e remédios de cada aldeia e
  caravana.
- Uma coroa dourada marca cada capital no mapa-múndi.
- Inspecione qualquer base para ver moradores, capacidade, estoque, produção, nível e guarnição.

## Requisitos

- **RimWorld 1.6.**
- **[Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077)**, carregado antes do RimCiv.
- **As DLCs são opcionais** no código: a Biotech traz crianças (sem ela, recém-nascidos chegam adolescentes) e a
  Odyssey traz a pesca. O RimCiv só foi testado com as cinco DLCs ativas.

## Compatibilidade

- **Incompatível:** Rim War e Economics & Demography. Os dois controlam a população das bases do jeito deles.
- **Sobreposição, não testado junto:** RimPacts (tratados e patches de raid próprios).
- **Testados juntos, sem erros:** Faction Territories and Vassalage e Vanilla Outposts, numa lista de 63 mods.
- **Saves existentes:** o RimCiv pode entrar numa partida em andamento. As bases existentes ganham sua geração
  fundadora e a maior vira capital. Tirar o mod de um save não é suportado.

### O que o mod altera no jogo

O RimCiv acrescenta um componente a todo `Settlement` do vanilla, então as bases da IA continuam sendo
assentamentos normais para comércio, missões e outros mods. Patches Harmony:

| Método alterado | Por quê |
|---|---|
| `PawnGroupMakerUtility.GeneratePawns` | Os defensores de uma base são seus moradores reais, em ondas |
| `SettlementDefeatUtility.CheckDefeated` | A base não cai enquanto houver defensores lá dentro |
| `IncidentWorker_RaidEnemy.TryExecuteWorker` | Raids humanas viram bandos reais, ou não acontecem no modo só do mundo |
| `IncidentWorker.TryExecute` | Menos ameaças do storyteller quando você já está em guerra |
| `SettlementProximityGoodwillUtility.AppendProximityGoodwillOffsets` | Reconhecimento de fronteiras |
| `FactionDialogMaker.FactionDialogFor` | Acrescenta o ramo Diplomacia ao console |
| `Settlement.GetFloatMenuOptions` | "Enviar emissário" e "Negociar" para caravanas |
| `Caravan.GetGizmos` | Botões "Fundar aldeia" e "Diplomacia" |
| `TileFinder.RandomSettlementTileFor` | Territórios, só durante a criação do mundo |

Também acrescenta dois botões na barra inferior, um objeto de mundo para os bandos e o objeto de mundo da aldeia.

## Opções

| Opção | Padrão |
|---|---|
| Começo de um mundo novo: Escasso, Povoado ou Cheio | Escasso |
| Facções se agrupam em territórios (mundos novos) | Ligado |
| Todas as facções podem chegar à era espacial | Ligado |
| Velocidade de pesquisa da IA | 100% |
| Facções constroem estradas | Ligado |
| Gravar estatísticas do mundo (CSV diário para equilíbrio) | Desligado |
| Capacidade da terra, eficiência do trabalho, natalidade, ritmo de expansão, intensidade de guerra | 100% |
| Limite de população mundial por assentamento | 12 |
| Defensores reais, raids reais | Ligado |
| Raids humanas vêm só do mundo simulado | Desligado |
| Dias entre ataques do mundo (nesse modo), alívio de guerra | 15 dias, 50% |

## Desempenho

Medido com 63 mods, cerca de 100 assentamentos e 650 moradores: o RimCiv custa cerca de 0,04 ms por tick. Cada
morador acrescenta cerca de 21 KB ao save. O limite do mundo impede que o save cresça sem fim.

## Limitações conhecidas

- Caravanas de comércio e visitantes mandados pelo storyteller ainda são gerados pelo jogo. Foram mantidos porque
  alguns itens só vêm deles.
- Bandos no mapa-múndi não interceptam suas caravanas, e você não intercepta os bandos.
- Lutas que você não assiste não deixam feridos: as pessoas morrem ou saem ilesas.
- Necessidades e humor dos moradores ficam congelados fora do mapa; a idade avança.
- Muralhas contam em batalhas simuladas, mas não aparecem no mapa de uma base que você ataca.
- Suas aldeias não têm oficina nem rebanho; só as bases da IA.

## Créditos

Desenvolvido por **Leaf Dev**.

Se você gosta do RimCiv e deseja apoiar seu desenvolvimento:
[Buy Me a Coffee](https://buymeacoffee.com/leafdev).

Inspirado em Rim War e Economics & Demography, com a regra oposta sobre de onde as pessoas vêm.
