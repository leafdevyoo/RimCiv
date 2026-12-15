# RimCiv — Economia e conteúdo de mods / Economy and mod content

[Português](#pt-br) · [English](#english) · Base `87646f7`, análise / review `ca1510d` · 2026-12-15

> **PT-BR** · Auditoria histórica da base indicada acima. Para o comportamento atual, consulte
> [catálogo e socorro](AI-TEST-1.7.md) e [validação](STATUS.md).
>
> **EN** · Historical audit of the baseline above. See [catalog and relief](AI-TEST-1.7.md)
> and [validation](STATUS.md) for current behavior.

## PT-BR

**Conclusão.** A IA já escolhe especializações e locais de expansão, mas raramente consegue ligar uma falta específica à produção, compra e entrega do ingrediente certo. Antes de ampliar o catálogo, convém medir qual necessidade ficou sem atendimento e por quê. As mudanças abaixo são propostas para avaliação do autor.

### Como uma necessidade vira uma ação hoje

| Etapa | Regra observada | Consequência a investigar |
|---|---|---|
| Trabalho local | [DoDailyWork](../Source/RimCiv/CommunityWork.cs#L144) converte comestíveis em nutrição, distribui horas de trabalhadores, reduz pesquisa com pouca reserva e processa colheita, comida silvestre, semeadura, rebanho, construção, coleta e oficina. A oficina pode reservar horas antes da construção. | Há escassez de horas. Uma oficina que não consegue pagar um trabalho pode devolver horas depois que a coleta já passou. Medir horas úteis e ociosas. |
| Especialização | [FactionRoles](../Source/RimCiv/CommunityRole.cs#L214) reavalia inicialmente e a cada 30 dias. Compara terras dentro da facção, eleva pesos por escassez de comida, minério e madeira, limita proporções e evita trocas frequentes. | O teste de apoio a uma mina ou madeireira usa proximidade a um fornecedor planejado. Não comprova excedente, mão de obra, trajeto nem entrega. |
| Reservas | A revisão compara estoque total com a soma de consumo × reserva sazonal. O [socorro](../Source/RimCiv/Community.cs#L460) exige 30 dias, seis trabalhadores e intervalo de dez dias. Procura destino abaixo de oito dias, distância inferior a 35 tiles e mesma facção ou tratado adequado. Envia 30% do estoque com até dois adultos. | Uma média favorável pode ocultar fome local. A regra fixa pode bloquear uma origem com excedente ou permitir que outra consuma sua reserva de inverno. O campo Workers inclui pessoas que podem não ser selecionadas por TakeAdults. |
| Distribuição | [DailyUpdate](../Source/RimCiv/Community.cs#L183) processa entreposto antes do socorro. Depois vêm tributo e outras decisões, incluindo migração e expansão, antes do comércio alimentar e da alimentação de especialistas. [Tributo](../Source/RimCiv/CommunityRank.cs#L171) protege a maior entre a reserva sazonal e 15 dias. [Comércio](../Source/RimCiv/CommunityTrade.cs#L55) exige oito dias além da reserva, pessoal, intervalo, sorteio, riqueza do comprador e acesso. | Várias rotinas disputam o mesmo excedente. O tributo posterior não prova que tenha causado uma recusa anterior. Identificar qual rotina utilizou cada carregador e quanto chegou. |
| Expansão | [FoundNewSettlement](../Source/RimCiv/Community.cs#L506) verifica condições da origem, sorteio, provisões e teto de 20 comunidades por facção. Pode priorizar uma sede regional. [GoalOf](../Source/RimCiv/ExpansionPlan.cs#L38) prioriza comida abaixo de 15 dias agregados, depois valor potencial de minério, fronteira ou terra. A seleção também avalia viagem, viabilidade, riscos e corredores. | A facção já tem objetivos. O minério é valorizado por preço, sem demanda específica da oficina. A regra de comida difere da revisão sazonal. Investigar se o teto interrompe expansão em mapas grandes. |
| Pesquisa | [CostToLeave](../Source/RimCiv/CommunityResearch.cs#L41) agrega metade do custo ajustado dos projetos elegíveis da próxima era, sem categoria de conhecimento. Há requisitos de nível da sede. | Novos projetos podem atrasar a era inteira mesmo sem produtos aproveitáveis pela IA. A era não prova que a facção dominou uma técnica individual. |

### Evidência reproduzível

Amostra anterior `coleta1`, mundo `brotherhood`, dez dias e mais três após recarga. As 1.275 avaliações por sistema são observações repetidas. Cada decisão registra a primeira barreira. A ordem dos testes influencia as frequências.

- Socorro — 1.025 barreiras de estoque, 114 de trabalhadores e 136 buscas sem destino. Nenhum envio emergencial. Houve outras rotas ativas. Em 46 das 136 buscas a origem já estava abaixo da reserva sazonal. Se 30% saíssem com consumo constante, 86 ficariam abaixo, incluindo as 46. É uma hipótese, não uma remessa realizada.
- Cancer Pests — Wason e Henmequa tinham zero dias de comida em todas as 13 observações de cada vila. Pest Port tinha 34,38–42,58 dias e reserva de 27,40. Enviou 52,09 de nutrição em tributo para Todeltoth. Em 29 das 33 buscas da facção, ao menos outra cidade da facção estava abaixo de oito dias antes e depois. A distância e o estado no tick da busca não foram registrados. Uma rota inviável continua sendo uma explicação possível.
- Wukuesh Pack — todas as 140 verificações de origem pararam por estoque. Vale investigar produção local e parceiros externos antes de alterar alcance.
- Expansão — 992 primeiras barreiras por população, 149 sorteios sem partida, 69 intervalos, 54 por comida, cinco por espaço na origem, três por trabalhadores, uma por não poder liberar colonos e duas partidas. Partida e fundação são eventos distintos.
- Imigração — 462 barreiras de reserva, 443 sorteios sem chegada, 201 de capacidade, 144 por fome, 22 por conflito ou mapa ativo e três chegadas. Não usar esses totais como metas de reposição.

Repetir com [relatório de socorro](../tools/relief_report.py) e [relatório de decisões](../tools/decision_report.py). Não somar replays de uma mesma campanha. A amostra não mede os efeitos de adicionar mods.

### Integração de conteúdo

| Conteúdo | O que o código reconhece | Onde pode divergir |
|---|---|---|
| Culturas | [PickCrop](../Source/RimCiv/TileProfile.cs#L173) lê ThingDef, cultivo no solo, fertilidade, estação, rendimento e nutrição humana. Escolhe uma cultura por perfil de terreno. | Exclui árvores, rebrota com harvestAfterGrowth positivo e produtos não alimentares. Não valida toda pesquisa ou comportamento customizado. O lote salvo guarda células e progresso, sem espécie. A colheita vira nutrição. Não presumir que exista o ingrediente específico no estoque. |
| Animais | [Tame](../Source/RimCiv/CommunityHerd.cs#L121) lê animais selvagens do bioma e frequência. Considera carga e, em pastagens, rebanhos que comem plantas. Usa pawns, trabalho, alimentação, reprodução simplificada, carne e couro. | Uma espécie de laboratório não deve aparecer livre por estar instalada. A rotina de reprodução usa um ciclo simplificado. Não vi coleta econômica genérica de leite, lã e ovos. Verificar dieta, estágios, reprodução especial e produtos por espécie. |
| Depósitos | [TileProfile](../Source/RimCiv/TileProfile.cs#L276) lê rochas de recurso com produto e frequência positiva. [GatherMaterials](../Source/RimCiv/CommunityWork.cs#L470) desconta a extração e ordena por preço. | Um depósito raro de alto valor pode ganhar prioridade sobre uma falta comum. A escassez mineral em FactionRoles soma uma categoria ampla de bens, inclusive materiais que não são minério. Construção usa madeira padrão, pedra local e aço. |
| Itens e equipamentos | [Catalogue](../Source/RimCiv/CommunityWorkshop.cs#L52) inclui básicos fixos e filtra equipamentos e vestuário das definições carregadas. Estoque, era e tipo de povoado restringem produção. | Estar no catálogo não comprova receita, uso, requisitos de raça ou compatibilidade. [TechGoods](../Source/RimCiv/CommunityTrade.cs#L205) usa uma lista parcial. Um bem novo pode virar matéria-prima genérica, afetar tributo e ser gasto por valor. |
| Receitas | [Affordable e Pay](../Source/RimCiv/CommunityWorkshop.cs#L84) consultam costList e material variável. Para certos básicos sem custo explícito, usa-se metade do valor em matéria-prima. Trabalho por unidade e saída unitária. | Não há resolução geral de RecipeDef. Filtros alternativos, lotes, bancadas, pesquisa, habilidade, subprodutos e processos externos podem mudar completamente o resultado. Se o mesmo material satisfizer dois requisitos, verificar o total combinado antes de descontar. |
| Estoque e saves | [Stockpile](../Source/RimCiv/Stockpile.cs#L10) associa definições a quantidades e remove chaves ausentes ao carregar. Há trabalho de oficina em progresso. | Não preserva identidade de instâncias, qualidade, material escolhido ou estado especial. Não equivale a garantir remoção segura de mods. Uma receita desaparecida com insumos já pagos precisa de política explícita. |

### Exemplos locais e limites da inspeção

Leitura estática de XMLs diretos nas pastas Defs apontadas por LoadFolders para 1.7. Sem resolver herança, patches, módulos condicionais ou lógica em C#. Instalação não implica ativação nem compatibilidade.

- Vanilla Plants Expanded — 18 ThingDefs com produto de colheita explícito, dos quais 11 com harvestAfterGrowth positivo, incluindo tomate. As sete demais não são sete culturas confirmadas. Há comportamentos próprios associados a chuva e frio.
- Vanilla Genetics Expanded — 100 RecipeDefs com produtos explícitos. Há duas receitas de um mesmo produto com saídas de uma e cinco unidades. Uma relação simples de um produto para um custo perderia essa diferença.
- Vanilla Furniture Expanded Factory — 94 definições PipeSystem.ProcessDef na pasta base examinada. Percorrer apenas RecipeDef não cobre esse mecanismo.
- Vanilla Books Expanded — VBE_Newspaper tem classe própria e recipeMaker. Tratar tudo como estoque intercambiável perderia estado do produto.

### Ordem proposta

1. **Diagnóstico passivo.** Criar um índice por sessão das definições finais carregadas pelo jogo. Registrar mod de origem, defName, categoria, motivos de aceitação e exclusão. Começar sem produzir nada novo. Reutilizar dados por definição e evitar percorrer o catálogo em cada comunidade.
2. **Demanda real.** Para comida, construção, saúde e produção, separar estoque livre, reserva, consumo comprometido, entregas previstas e prazo. Registrar por que uma necessidade não foi atendida. Uma encomenda a caminho não é estoque disponível.
3. **Receitas simples.** Associar produto a várias receitas e processos válidos. Começar com insumos determinísticos, quantidades e saídas conhecidas. Verificar conhecimento da própria facção, instalações, habilidade, trabalho e disponibilidade conjunta. Reservar uma única vez e creditar só ao concluir. Não gerar simultaneamente nutrição e o mesmo alimento físico.
4. **Casos especiais.** Tratar recursos com estado, cadeias cíclicas, produtos de animais, culturas perenes e fábricas com adaptadores optativos. Sem suporte, conservar o comportamento anterior e registrar a limitação. Evitar chamadas que dependam do mapa ou da pesquisa do jogador. Mod ausente não deve ser dependência obrigatória.
5. **Decisões do autor.** Definir se o conhecimento segue eras ou projetos por facção, se instalações são níveis simulados ou estruturas, e quais produtos exigem identidade física. Não inferir essas regras do preço do item.

### Critérios de validação futura

Usar perfis descartáveis, primeiro Core, Harmony, DLCs e RimCiv, depois um mod por vez e combinações. Comparar sementes e execuções repetidas. Testar receita em lote, insumos sobrepostos, falta de ingrediente, ausência de bancada, cultura inacessível, animal fora do bioma, recurso especial e trabalho recarregado pela metade. Verificar estoque antes/depois, exclusões, duplicações, pesquisa, sobrecarga do catálogo, TPS e save aos 30, 60 e 120 dias. Testar retirada de conteúdo apenas em cópia descartável e distinguir falhas do próprio mod externo.

## English

**Finding.** Factions already specialize and select expansion sites. The main missing link is taking a shortage of a particular input through procurement, processing, transport and actual delivery. Measure where requests fail before enlarging the catalogue. All changes discussed below are proposals for author review. The Portuguese tables above link directly to the relevant source methods.

### Current decisions

- **Labor.** DoDailyWork converts edible goods to pooled nutrition, budgets labor, scales research down when food runs low, then processes harvests, wild food, sowing, animals, construction, gathering and workshops. Workshop hours can be returned after gathering has already run. Measure unused labor.
- **Specialization.** FactionRoles reviews initially and every 30 days. Relative land scores, food, ore and timber pressure, role limits and change thresholds influence choices. A nearby planned feeder qualifies a mine or lumber camp for support without proving surplus, labor, travel or delivery.
- **Food.** Role planning compares total stock with consumption-weighted seasonal reserves. Emergency relief needs 30 food days, six workers and ten days since the last dispatch. It looks for a town below eight days within less than 35 tiles, in the same faction or covered by a qualifying treaty. It sends 30% of stock with up to two adults. Worker count does not guarantee eligible porters. The fixed rule can both exclude donors with surplus and expose others to winter shortages.
- **Distribution.** Corridor planning precedes emergency relief. Tribute, migration and expansion can precede food sales and specialist feeding. Tribute protects the higher of 15 days and seasonal needs. Food sales require eight spare days above reserve, labor, cooldown, a roll, buyer wealth and reachability. Later tribute does not establish why an earlier search failed.
- **Expansion.** Origin eligibility, a roll, provisions and a 20-town faction cap precede departure. Regional seats may take precedence. GoalOf prioritizes aggregate food below 15 days, then ore value, frontier or land. Scoring also considers travel, survival, threats and corridors. Ore price need not reflect workshop demand. Check the cap on large maps.
- **Research.** CostToLeave counts half the adjusted cost of eligible next-era projects without knowledge categories. Seats also need adequate development. Mods can increase era costs without giving the AI useful goods. Era alone cannot establish individual project knowledge.

### Evidence

Earlier disposable brotherhood run, ten days plus three after reload. Each of three systems had 1,275 repeated evaluations. Only the first blocker is recorded.

- Relief stopped on stock 1,025 times, labor 114 times and destination selection 136 times. Other routes operated. Of those 136 searches, 46 origins were already below seasonal reserves. A hypothetical 30% shipment at constant consumption would leave 86 below, including those 46. No actual emergency shipment occurred.
- Cancer Pests had zero food days in all 13 checks each at Wason and Henmequa. Pest Port had 34.38–42.58 days against a 27.40-day target and sent 52.09 nutrition in tribute to Todeltoth. In 29 of 33 unsuccessful searches another town was below eight days both before and after. Exact search-time distance and stock remain unknown. Wukuesh Pack failed the stock gate on all 140 checks, suggesting a separate production or external supply investigation.
- Expansion recorded 992 population blocks, 149 missed rolls, 69 cooldowns, 54 food blocks, five room-at-home blocks, three worker blocks, one inability to spare settlers and two departures. Departure does not guarantee founding.
- Immigration recorded 462 reserve blocks, 443 missed rolls, 201 capacity blocks, 144 hunger blocks, 22 local conflict or open-map blocks and three arrivals. These are not replacement targets. Use the linked reports on distinct timelines. This run does not measure mod effects.

### Content coverage

| Area | Current behavior and gaps |
|---|---|
| Crops | PickCrop chooses one eligible ground crop per terrain profile by yield, growing season, fertility and human nutrition. Trees, positive regrowth and nonfood products are excluded. Custom behavior and research are not fully checked. Saved batches lack species identity. Harvest adds nutrition rather than specific recipe ingredients. |
| Animals | Tame considers local biome frequency, pack animals and plant-eating herd animals on pastures. Real pawns require food and labor. Breeding is simplified. Meat and leather are supported. No general economic collection of milk, wool or eggs was found. Lab species should not appear in the wild solely because they are installed. |
| Deposits | Resource rocks with a product and positive scatter frequency enter the model. Gathering depletes deposits and orders by price. Expensive rare goods may outrank missing staples. The role planner counts a broad raw-goods class toward ore supply. Construction uses standard wood, local stone and steel. |
| Goods | Catalogue combines fixed basics and filtered equipment and apparel from loaded definitions. Era, town type and stock limit production. Catalogue membership cannot prove use or race compatibility. TechGoods can mistake new finished goods for raw materials and spend their value or send them as tribute. |
| Recipes | Affordable and Pay read fixed and variable material costs, with a half-market-value fallback for some basics. Workshop output is one unit. There is no general RecipeDef resolver for alternatives, batches, stations, skills, projects, byproducts or external processes. Check overlapping inputs together before deduction. |
| Saves | Stockpile stores counts by definition and cleans missing keys. It lacks per-instance quality, material and special state. Workshop work can be unfinished. Define how to handle missing recipes with prepaid inputs. Removing mods is not guaranteed safe. |

Static inspection of base Defs folders selected for 1.7 by LoadFolders found 18 explicit harvest products in Vanilla Plants Expanded, including 11 positive regrowth entries such as tomato. The others are not necessarily supported. Some plants have custom rain or cold behavior. Vanilla Genetics Expanded had 100 explicit product recipes including one- and five-unit variants of one product. Vanilla Furniture Expanded Factory had 94 PipeSystem.ProcessDef entries outside RecipeDef. Vanilla Books Expanded has a newspaper with a custom class and recipeMaker. XML inheritance, patches, conditional folders, runtime behavior and actual activation were not resolved. These are examples, not compatibility results.

### Proposed sequence and testing

1. Index final loaded definitions once per session in observation mode. Record package, defName, class and inclusion or exclusion reasons. Avoid per-town catalogue rescans.
2. Track free stock, reserves, committed consumption, expected deliveries and deadlines for food, construction, health and manufacturing. Do not count traveling goods as on hand.
3. Support multiple deterministic recipes per product first. Validate faction knowledge, facilities, skills, work, joint input quantities and actual yields. Reserve once, credit on completion and prevent double counting food as nutrition and inventory.
4. Use optional adapters for stateful goods, cyclic chains, animal products, perennials and external factories. Preserve previous behavior and report exclusions when unsupported. Do not depend on player research, loaded player maps or a mandatory third-party package.
5. Author decisions include era versus individual research, facility levels versus structures, and which goods require physical identity.

Test in disposable profiles with the official baseline, single mods and combinations across repeated seeds. Cover batch output, overlapping inputs, missing ingredients or benches, unavailable crops, out-of-biome animals, custom resources and mid-job reloads. Check stock conservation, exclusions, duplicates, research, indexing overhead, TPS and saves at 30, 60 and 120 days. Only test content removal on disposable copies and isolate upstream failures.
