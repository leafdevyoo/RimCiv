# RimCiv — continuidade / handoff

## 2026-12-15 · Classificação e catálogo / Classification and catalog

- **PT-BR** · Base `116bd5b`. Índice das definições finais para culturas e depósitos, filtros de rebanho compartilhados, separação entre insumos genéricos, bens fabricados, moeda e itens protegidos. A escassez mineral considera produtos de depósitos. Estatísticas geram um retrato `economy-<semente>.csv` por mundo carregado no primeiro fechamento diário. Os dois builds passaram. O primeiro relatório revelou madeira classificada como bem fabricado e couro remendado como matéria-prima. Correção verificada em `econ-indexfix`, dia adicional de uma cópia do save 1.7, auditoria de 666 pessoas OK. As seis culturas e sete rochas candidatas dependem do terreno. As 294 receitas com saída estão apenas inventariadas nesta etapa. Próximo passo é testar custos e lotes.
- **EN** · Base `116bd5b`. Cached final crop and deposit definitions, shared herd filters, distinguished generic inputs, manufactured goods, currency and protected items. Ore scarcity uses deposit products. Statistics write an `economy-<seed>.csv` snapshot at the first daily close per loaded world. Both builds passed. First report exposed wood counted as finished and patchleather as raw. Verified fixes on a 1.7 save copy in `econ-indexfix`, one day, audit of 666 people passed. Six candidate crops and seven deposits still depend on terrain. The 294 recipes with outputs are inventory only at this stage. Next test costs and batches.

## 2026-12-15 · Socorro por excedente / Surplus relief

- **PT-BR** · Base `5db48b4` incorporada por avanço direto local de `teste-ia-1.7`. Socorro e corredor compartilham carregamento. Socorro protege a reserva sazonal, desconta comida direta a caminho, verifica trabalhadores civis, rota e capacidade. Diagnóstico separa distância, trajeto e necessidade coberta. Builds 1.6 e 1.7 e três testes Python passaram. Na cópia 1.7 `econ-relief` de brotherhood, dez dias espontâneos, 980 avaliações, três envios, três cobertas e 49 fora do alcance (26 na Cancer Pests). Auditorias e recarga de 665 habitantes OK. Envios não comprovam entrega. Sem teste em jogo 1.6. Próxima ação é verificar materiais e receitas nas definições carregadas.
- **EN** · Base `5db48b4` via local fast-forward on `teste-ia-1.7`. Relief and corridor share loading. Relief protects seasonal reserves, counts direct inbound food and checks civilian labor, reachability and capacity. Separate distance, route and covered diagnostics. Both builds and three Python tests passed. The isolated 1.7 brotherhood replay `econ-relief` ran ten natural days, 980 checks, three dispatches, three covered and 49 outside range (26 in Cancer Pests). Audits and reload of 665 people passed. Dispatch does not prove delivery. No 1.6 runtime test. Next check materials and recipes in loaded definitions.

## 2026-12-15 · Economia e mods / Economy and mods

- **PT-BR** · Base `ca1510d`. [Auditoria bilíngue](ECONOMY-MODS.md) do fluxo econômico, especialização, expansão, pesquisa e conteúdo externo. Conferidos código, 13 dias anteriores de `coleta1` e exemplos XML locais. Em 13 avaliações por vila, Wason e Henmequa tinham zero dias de comida enquanto Pest Port tinha mais de 34. Distância no instante da busca desconhecida. Há reconhecimento parcial de conteúdo e processos fora de RecipeDef. Sem mudanças no jogo ou validação de compatibilidade. Próxima ação sugerida é medir definições finais e exclusões em perfil descartável, sem produção nova.
- **EN** · Base `ca1510d`. [Bilingual audit](ECONOMY-MODS.md) of the economy, specialization, expansion, research and external content. Reviewed source, 13 prior test days and local XML examples. Across 13 checks per town, Wason and Henmequa had zero days of food while Pest Port had over 34. Search-time distance remains unknown. Partial discovery and processes outside RecipeDef found. No gameplay changes or compatibility validation. Suggested next step is observing final definitions and exclusion reasons in an isolated profile before adding production.

## 2026-12-15 · Triagem de socorro / Relief screening

- **PT-BR** · Base `87646f7`. Análise externa, sem mudar o jogo. Rode `python tools/relief_report.py "decisions-brotherhood.csv"` com o caminho do CSV. Acrescente `--pairs` para ver pares de origem e destino candidatos. No teste anterior de 13 dias em `coleta1`, 39 de 136 buscas sem destino ocorreram entre duas avaliações consecutivas de outra cidade da mesma facção abaixo de oito dias, separadas por até 60000 ticks na mesma sessão. Foram 29 de 33 na Cancer Pests e 10 de 13 no Império. Uma busca pode ter vários pares. Não prova distância, disponibilidade simultânea ou falha. Das 136 origens avaliadas (com repetições), 46 já estavam abaixo da reserva sazonal e 86 ficariam abaixo se enviassem 30% com consumo constante, incluindo essas 46. Nenhum socorro saiu. Três testes unitários passaram. Próxima etapa é medir alcance e estoque no instante da busca e comparar outras sementes.
- **EN** · Base `87646f7`. Read-only report above. Use `--pairs` for candidate pairs. In the earlier 13-day run, 39 of 136 unsuccessful destination searches fell strictly between consecutive below-eight-day checks in another same-faction town within 60000 ticks in one session. Cancer Pests accounted for 29 of 33 local searches and the Empire 10 of 13. Multiple pairs can share one search. This does not establish distance, simultaneous availability or failure. Among 136 repeated observations, 46 were already below seasonal reserve and 86 would be below after a hypothetical 30% shipment at constant demand, including those 46. No relief was dispatched. Three unit tests passed. Next, sample range and stock at search time and compare other seeds.

## 2026-12-15 · Coleta de decisões / Decision logging

- **PT-BR** · Base `0332362` na branch `diagnostico-economia-1.7`. A configuração existente de estatísticas também grava `decisions-<semente>.csv` por dia e ao salvar. Socorro, expansão, imigração, cargas, entregas e trocas. [Campos e análise](AI-TEST-1.7.md). Builds 1.6 e 1.7 limpas. 1.6 apenas compilada. Backup fora de Mods. DLL 1.7 instalada idêntica à de `test-runs/RimCiv-1.7-coleta.zip`.
- **EN** · Base `0332362`. Existing statistics switch also writes a daily and save-time decision CSV for relief, expansion, immigration, dispatch, delivery and barter. [Fields and analysis](AI-TEST-1.7.md). Clean builds for both versions, 1.6 build only. Backup outside Mods. Installed 1.7 DLL matches the ZIP above.
- ZIP SHA-256 `7ED056A4510510565BEE3C652199B1D4B7BE8CE038412CD471AA05EECDF4BE21`
- DLL SHA-256 `8FFC7BA19D4E701662D61B7BF63DFBED92D213A2C7E38F0C546D0B211AC6B376`
- **PT-BR** · `test-runs/coleta1` em cópia de brotherhood do dia 30, mais dez dias (10902 TPS), recarga 664/664, mais três (8749 TPS), 659/659. Nenhum erro nos logs. 3910 linhas válidas em 476523 bytes. 38 viagens ligadas a entrega ou troca, cinco cruzando a recarga. Sete sem conclusão observada e duas chegadas sem saída registrada. Dos 1275 exames de socorro, 1025 pararam por reserva, 114 por trabalhadores e 136 por destino. Houve 199 avaliações locais abaixo de oito dias, não necessariamente pedidos explícitos. O envio emergencial não ocorreu naturalmente. O relatório passou em casos sintéticos de recarga, retorno no tempo, destino divergente e escrita parcial. Próximo passo é examinar outra semente, validar a interface e comparar reservas e alcance antes de mudar regras.
- **EN** · Disposable brotherhood day 30 copy, ten days (10902 TPS), reload 664/664, three more (8749 TPS), final 659/659. No logged errors. 3910 valid records in 476523 bytes. 38 matched trips including five across reload, seven open and two arrivals without observed dispatch. Of 1275 relief checks, 1025 stopped on stocks, 114 on labor and 136 on destinations. 199 observations below eight days, not necessarily requests. No natural emergency dispatch observed. Synthetic checks covered reloads, rewinds, wrong destination and partial writes. Next, examine another seed, visually test the panel and compare reserves and range before policy changes.

## 2026-12-15 · Diagnóstico de abastecimento / Food supply diagnostics

- **PT-BR** · `main` e `teste-ia-1.7` publicadas em `6ca57c8`. Nova branch `diagnostico-economia-1.7`. Censo → Abastecimento mostra estoque em dias, reserva, fome, nutrição em missões Supply e o primeiro motivo real que interrompeu o último envio emergencial ou o destino e quantidade despachada. Busca por cidade/facção, filtro e salto ao mapa. A decisão fica somente em memória e aguarda a próxima avaliação ao carregar. Não altera a política da IA nem menus nativos.
- **EN** · Published main and test at `6ca57c8`. New branch `diagnostico-economia-1.7`. Census → Food supply shows days of food, target, hunger, inbound Supply nutrition and the first actual rejection or dispatch amount and destination for emergency relief. Search, filter and map jump. Decisions are session-only and refresh after loading. No policy or vanilla menu changes.
- **PT-BR** · Builds 1.6/1.7 sem erros ou avisos, 18 chaves novas conferidas nos dois idiomas. ZIP `test-runs/RimCiv-1.7-diagnostico.zip` verificado, sem instalação. O teste do relatório cobriu recarga, linha parcial, janela e limites. No CSV anterior de brotherhood, a Dueirgalbor League registrou ao menos uma comunidade com fome em 36/120 dias, todos com estoque agregado para ao menos 15 dias. Wukuesh Pack teve 93 dias de fome, nenhum com esse estoque. Não há evidência suficiente para distinguir distância, trabalhadores e estoque local. Próximo passo é validar o painel em perfil descartável e medir entregas antes de mudar prioridades.
- **EN** · Clean 1.6/1.7 builds, 18 new keys checked per language. Verified ZIP above, not installed. Report checks covered replay, partial row, window and thresholds. In the previous brotherhood CSV the Dueirgalbor League had hunger somewhere on 36/120 days, each with at least 15 days of aggregate stock. Wukuesh Pack had 93 such hunger days, none with that stock. Distance, labor and local stock remain unresolved. Next, verify the panel in a disposable profile and measure deliveries before changing priorities.

## 2026-12-15 · Pacote para campanha / Campaign build

- **PT-BR** · ZIP local `test-runs/RimCiv-1.7-demografia.zip`. DLL instalada idêntica à empacotada. Backup prévio fora de Mods. Base `c46994b` mais imigração. Em `demo-arrivals` uma chegada falhou na auditoria e o save mostrou um acessório de cabeça. A fábrica agora limpa itens apenas do adulto recém-gerado antes da admissão. Os 120 dias abaixo foram observados antes desta correção. Na versão final, cópias do dia 30 com 667 pessoas passaram nos dois testes de 1.7 abaixo. Compilação 1.6 e 1.7 limpa.
- **EN** · Local ZIP above matches the installed DLL, with backup outside Mods. Base `c46994b` plus immigration. One arrival failed validation in `demo-arrivals` and a headwrap was visible in the save. The factory now clears gear only from the freshly generated adult before admission. The 120-day run below predates this fix. Both versions built cleanly. Two copies of day 30 with 667 people passed the following final 1.7 checks.
- ZIP SHA-256 `F9197E6EA76C36EAB20C4F98730983413ECA91FAA4116A6C24F26E6C3B700031`
- DLL SHA-256 `3B12B4536B2D675B28D4FAAAB7D9C866287CA0C70BC352AE759F9512B09D1620`
- **PT-BR** · `demo-clean` sem limite, 15 dias, 19 nascimentos, 3 chegadas externas verificadas sem itens e 35 mortes, recarga 654/654, 10222 TPS. `demo-clean-cap` com 4 por comunidade, cinco dias, quatro tentativas de nascimento barradas, nenhuma entrada externa, 13 mortes, 654/654, 8353 TPS. O teto inicial de 392 preservou as 667 pessoas. No teste anterior `demo-lowcap` foram seis bloqueios e a recarga preservou 653/653.
- **EN** · Uncapped `demo-clean`, 15 days, 19 births, three verified unequipped arrivals, 35 deaths, reload 654/654, 10222 TPS. At four per town, `demo-clean-cap` kept 667 despite a 392 cap, blocked four births, zero arrivals, 13 deaths, 654/654 after five days, 8353 TPS. Previous `demo-lowcap` blocked six births and reloaded at 653/653.
- **PT-BR** · `demo-mods` falhou na conferência da lista antiga. O jogo removeu cinco IDs ausentes. Com 59 das 64 entradas, um dia terminou em 814/814, 2703 TPS, save de 40033837 bytes e zero erros no log. Avisos de Map Mode Framework e motor. Próxima etapa é verificar visualmente configurações, Censo e avisos em campanha descartável, comparar mais sementes e controles sem imigração e observar fome prolongada.
- **EN** · `demo-mods` failed the old list check. The game removed five unavailable IDs. With 59 of 64 entries one day finished at 814/814, 2703 TPS, 40033837 bytes saved and zero log errors. Map Mode Framework and engine warnings remain. Next, check settings, census and notices visually in a disposable game, compare more seeds and immigration-off controls, and track prolonged hunger.
- IDs ausentes / missing IDs · `dakkpasserida.animareplant`, `ykara.elstrages.epoe`, `mehni.pickupandhaul`, `jaeger972.factionterritories`, `mitasamodel.outfitted`.

## 2026-12-15 · Imigração / Immigration

- **PT-BR** · Base `c46994b`. Um adulto externo por chegada, intensidade de 0 a 300% (100% padrão, aldeias do jogador desligadas), prosperidade e paz locais persistentes. Sem bônus por perdas ou progresso do jogador. Ver [regras e opções](AI-TEST-1.7.md). O novo CSV separa entradas, nascimentos e bloqueios. Nova geração e compilação 1.6/1.7 sem erros ou avisos. A 1.6 só foi compilada.
- **EN** · Base `c46994b`. One adult per external arrival, 0–300% rate (default 100%, player hamlets off), saved local prosperity and peace. No scaling with casualties or player progress. See [rules and controls](AI-TEST-1.7.md). Separate CSV counters for arrivals, births and blocked attempts. Both builds clean. 1.6 build only.

### brotherhood · 30% · 1.7 · `test-runs/demo-natural`

Observação sem eventos forçados, limite padrão até o dia 60, desligado até 120 e reativado na recarga. Cada linha cobre um intervalo. Memória gerenciada no fim, TPS do laço de teste. / Observation without scripted events, default cap through day 60, off through 120 and restored on reload. Interval counts, managed memory at end and test loop TPS.

| Dias / days | Pessoas / people | Nasc. / births | Externos / external | Óbitos (combate) / deaths (battle) | Fundações / founded | Abandonos / collapsed | Fome final / hungry towns | TPS | MiB | Save bytes |
|---|---|---|---|---|---|---|---|---|---|---|
| 0–30 | 699 → 667 | 25 | 10 | 67 (60) | 8 | 8 | 6 | 9290 | 456 | 18985995 |
| 30–60 | 667 → 639 | 27 | 12 | 67 (25) | 6 | 10 | 8 | 11215 | 434 | 17547212 |
| 60–120 | 639 → 650 | 50 | 21 | 60 (27) | 8 | 8 | 5 | 12301 | 630 | 17684735 |

- **PT-BR** · 25 auditorias corretas com recargas aos 30/60/120. 699 + 102 + 43 − 194 = 650 (599 residentes + 51 viajantes). O CSV do último fechamento diário registrou 597 residentes, dois a menos que a auditoria ao salvar. 98 → 91 comunidades, 64 envios de comércio de comida, 11 de mercadores, cinco campanhas, nenhuma incursão contra o jogador. Pesquisa agregada no CSV 11759 → 16500 → 24051. Nenhum nascimento bloqueado. Glelok recebeu 12 imigrantes sem registro diário de fome. Wukuesh Pack ficou com um residente, sem imigração, após 47 mortes fora de combate. Dia 60 com seis residentes em quatro comunidades e 19 a 26 dias de fome no XML. Não isolamos as causas das mortes. Sem erros no log, avisos de rituais, UnityStubs e encerramento. Uma semente e períodos diferentes não isolam efeitos do limite. A versão posterior acrescenta auditoria de chegada, opções de teste, dicas e contagem das evacuações em `internalArrivals`.
- **EN** · 25 balanced audits including 30/60/120 reloads. 699 + 102 + 43 − 194 = 650 (599 residents and 51 traveling). Last daily CSV had 597 residents, two fewer than the save audit. 98 → 91 towns, 64 food trade dispatches, 11 merchants, five campaigns and no raids on the player. Aggregate research at checkpoints 11759 → 16500 → 24051. No births blocked. Glelok gained 12 immigrants without recorded hunger. Wukuesh Pack ended with one resident and no arrivals after 47 noncombat deaths. Its four towns had six residents and 19–26 hunger days at day 60. Specific death causes remain unknown. No logged errors, ritual, UnityStubs and shutdown warnings. A single seed with different periods cannot isolate cap effects. The subsequent build adds arrival checks, test switches, tooltips and evacuation counts in `internalArrivals`.

## 2026-12-15 · Limite / Population cap

- **PT-BR** · Base `6fedb11`. Referência inicial separada, limite opcional por nascimento contando viajantes e ausentes, aviso a cada dez dias no máximo. Builds 1.6 e 1.7 sem erros ou avisos. Em `test-runs/demo-cap1` (1.7), dia 1 sem limite 714 pessoas, recarga com limite 714 (124 em trânsito), dia 2 com nove mortes em combate e 705 pessoas, 3183 e 3037 TPS. Sem erros, avisos do motor. Sem nascimentos bloqueados observados. Próxima etapa é a imigração.
- **EN** · Base `6fedb11`. Separate seeding setting, optional per-birth cap including travelers and absentees, notice at most every ten days. Both builds clean. Uncapped day 1 and capped reload preserved 714 people including 124 traveling. Day 2 ended at 705 after nine battle deaths. No logged errors, engine warnings remain. No blocked births observed. Next comes immigration.

## 2026-12-15 · Integração / Integration

- **PT-BR** · Após `8a25287`, o único conflito foi no README. Mantivemos a apresentação, o convite em inglês e links para os dois guias. A DLL coincide com `ea4d9b4`. A 1.7 continua experimental.
- **EN** · After `8a25287`, only the README conflicted. We retained the project overview, English playtest invitation and links to both guides. The DLL matches `ea4d9b4`. Version 1.7 remains experimental.

- **PT-BR** · Base de testes `36a7075` e main `24c8688`. Os dois ZIPs da 1.6 saíram do índice. A beta continua disponível em `beta-comunidade`, onde conferimos o arquivo de download. A integração preserva a DLL pública da beta. Sem novas simulações. Próxima etapa após a integração é avaliar as propostas demográficas do autor.
- **EN** · Test baseline `36a7075` and main `24c8688`. Both 1.6 ZIPs were untracked. We verified the download archive on `beta-comunidade`. Integration retains the public beta DLL. No new simulations were run. Next, review the author's demographic proposals after integration.

## Distribuição anterior / Previous test package

- **PT-BR** · ZIP experimental para RimWorld 1.7 em `test-runs/RimCiv-1.7-ai-test.zip`, fora do Git. A DLL instalada e a do ZIP têm o mesmo SHA-256. Use uma única cópia do RimCiv com Harmony antes do Core e RimCiv depois dos DLCs. Comece uma campanha de teste separada. A beta pública permanece na 1.6.
- **EN** · The Git-ignored path above contains the experimental 1.7 ZIP. Installed and packaged DLLs have matching SHA-256 hashes. Use one copy, load Harmony before Core and RimCiv after the official DLCs, and start a separate test game. The public beta stays on 1.6.
- ZIP SHA-256 `23B67920BD0362C9AD64126B6C9F5CF1511F65CAB11BE1639F9D7CC939396AC4`
- DLL SHA-256 `4279EC4306A3ECD6E9DDF0C6DB6B66587F844E2DD58EFB09C1D5D587B416DFDC`
- Backup inicial / Initial backup · `test-runs/layers/backup`

## Próxima etapa / Next step

Verificar manualmente Censo, Exército, mapa, textos, controles e ritmo de jogo em uma campanha de teste nova. Acompanhar vilas pequenas e abastecimento no inverno em outras sementes. As execuções sem interface não validam a experiência visual. Não foi testada a migração de campanhas da 1.6.

Check Census, Army, world map, translations, controls and pacing manually in a new test game. Compare small settlements and winter supply across more seeds. Headless runs do not validate visuals. Migration of 1.6 campaigns remains untested.

## 2026-12-14 · Retomada / Baseline

**PT-BR** · Base remota `teste-ia-1.7` em `0a5820b`, anterior `beta-comunidade` em `ea4d9b4`. Cópia local limpa ao iniciar. A beta jogável inclui população, produção, especialização, logística, pesquisa, guerras, diplomacia, aldeias, Censo, Exército, mapa e CSV. O ramo experimental acrescenta estimativa de força e perdas, proteção de trabalhadores e comida, custo de viagem na expansão e ajuste de pesquisa em crises.

**EN** · Clean checkout from `origin/teste-ia-1.7` at `0a5820b`, based on `beta-comunidade` at `ea4d9b4`. The playable beta covers population, production, town roles, logistics, research, war, diplomacy, hamlets, Census, Army, map and CSV. The experiment adds strength and loss estimates, labor and food safeguards, travel costs and research adjustments during shortages.

### Teste anterior / Previous test

RimWorld 1.7.5028 rev893 · Harmony 3 RC11 · Core + Royalty, Ideology, Biotech, Anomaly, Odyssey + RimCiv · SDK 10.0.401. Perfil / profile `20261214-210511-2f558c/continuacao-20261214-210758-067d68/perfil-teste` under `~/RimCiv-Testes`.

- **PT-BR** · 30 dias em 454 s (≈3.965 ticks/s no laço de teste). 95 comunidades e 734 residentes no início. As oito auditorias fecharam, incluindo 713 residentes + 26 em grupos + 14 ausentes = 753 no fim. Houve 38 mortes, cinco fundações na crônica e abandono de Duwanra, sem causa confirmada. O teste injeta pessoas, pesquisa e conflitos. O saldo inclui essas intervenções. Save de 43.807.529 bytes, marcadores `saved` e `done`.
- **EN** · 30 days in 454 s (≈3,965 test ticks/s). Started with 95 communities and 734 residents. All eight audits balanced, ending at 713 residents + 26 in bands + 14 away = 753. 38 deaths, five foundings in the chronicle and one abandonment (Duwanra, cause unknown). Scripted people, research and conflicts affect totals. Save size 43,807,529 bytes with both completion markers.
- **Falha / Failure** · `Player.log` (PID 14828) recorded 9,999 tile errors during world generation in `Patch_FactionHomelands` and hit the message limit. O log saturou ao comparar camadas distintas. Corrigir as distâncias e repetir com mundo novo e recarga / Fix cross-layer distances and rerun with a fresh world and a reload.

### Camadas / Planet layers

- **PT-BR** · A formação de territórios e o censo geográfico agora usam a superfície. A seleção de locais e destinos terrestres respeita a camada de origem. O primeiro processo com janela oculta parou antes do teste. Com `-headless`, um novo mundo com Odyssey avançou um dia em 38 s, salvou e encerrou com código 0, sem erros de tile ou outros erros no log. Auditoria final 834/834. Avisos do motor e de descarte de um emissário gerado pelo teste. Próxima etapa é conferir uma campanha maior e recarregar.
- **EN** · Homeland generation and geographic checks now use the surface. Land destinations stay on the source layer. The hidden window stalled before testing. In headless mode a fresh Odyssey world ran for one day in 38 s, saved and exited with code 0. No tile or other errors in the log, final audit 834/834. Engine warnings and a test envoy discard warning remain. Next run a longer campaign and reload.

### IA e logística / AI and logistics

- **PT-BR** · A seleção de especializações pesa a reserva sazonal pelo consumo diário de cada comunidade. A expansão confere a origem uma vez por busca e usa a mesma quantidade de provisões no plano e na partida. Os colonos descontam a comida pelo tempo real de viagem e voltam se ela acabar. O contador de fundações só sobe ao criar a vila. O descarte de animais passa pelo gerenciamento de pawns do jogo. Não houve mudança de formato de save.
- **EN** · Town roles weigh seasonal needs by daily consumption. Expansion checks the source once per site search and uses the same provisions for planning and departure. Settlers eat during actual travel and turn back if supplies run out. Only successful foundings count. The game manages discarded animals. No save schema changes.
- **Build** · SDK 10.0.401, 1.7.5028 rev893 (net10.0) e / and 1.6.4630 rev466 (net48), 0 errors, 0 warnings after NuGet restore. A 1.6 foi apenas compilada / 1.6 build only.

### Automação / Automation

- **PT-BR** · [O roteiro de teste](AI-TEST-1.7.md) descreve a execução da 1.7 sem interface e o modo `-Observe`. O runner preserva os logs, confere o processo, compara a população após a recarga e verifica as linhas diárias no CSV. As verificações incluem a proteção da origem, provisões e cautela após perdas. O teste observa dias de comida na chegada de colonos. Mantenha os arquivos de teste e backups em `test-runs/`, ignorado pelo Git.
- **EN** · [The test guide](AI-TEST-1.7.md) covers headless 1.7 runs and `-Observe`. The runner preserves logs, checks the process, compares population after reload and checks daily CSV coverage. Tests cover home reserves, provisions, loss sensitivity and logging the food settlers bring. Local test profiles and backups stay in the Git-ignored `test-runs/`.
- **Mods** · [Harmony Mod 3.0.5.0 / library 3.0.0 RC11](https://github.com/pardeike/HarmonyRimWorld/releases/tag/v3.0.5.0). 65 pacotes locais distintos. Três declaravam 1.7 no início (Harmony, IsoRim17 e RimCiv experimental) e dez após as atualizações. Perfil pessoal apenas com Core e cinco DLCs. A lista salva da 1.6 contém outros 56 mods além de Harmony e conteúdo oficial. Rim War está instalado e fora dessa lista. / 65 distinct local packages, three declaring 1.7 initially and ten after updates. Personal profile uses Core and five DLCs. The saved 1.6 list adds 56 mods beyond Harmony and official content. Rim War is installed but excluded from that list.

### Observação / Observation · `test-runs/observe30/profile`

Mundo / world `rick` · 30% · Core + 5 DLCs + Harmony + RimCiv. Os dados abaixo são de um mundo novo, separado dos testes roteirizados. / New world, separate from the scripted test. Cada linha cobre um intervalo / Each row covers one interval.

| Dias / days | Pessoas / people | Nascimentos / births | Óbitos (combate) / deaths (battle) | Fundações / founded | Abandonos / collapsed | Fome no fim / hungry towns at end | TPS | Save (bytes) |
|---|---|---|---|---|---|---|---|---|
| 0–30 | 734 → 763 | 40 | 11 (10) | 3 | 0 | 2 | 3330 | 28006249 |
| 30–60 | 763 → 760 | 33 | 36 (15) | 7 | 4 | 5 | 3513 | 27085142 |
| 60–120 | 760 → 755 | 67 | 72 (41) | 4 | 1 | 5 | 4398 | 27501775 |

- **PT-BR** · 30 dias em 540 s. 39 origens elegíveis passaram pelas verificações de reservas, distância e recrutamento. Nenhum erro no log, avisos de UnityStubs e do motor ao sair. As 8 auditorias fecharam. Recarga com 730 residentes e 33 pessoas em trânsito, total 763 preservado. Houve avisos de rituais ocultos na recarga. A próxima etapa é avançar a partir desse save. A partir do dia 30 a DLL também registra a comida ao fundar uma vila.
- **EN** · 30 days in 540 s. Checks covered 39 eligible sources, home reserves, travel and recruitment. No logged errors. UnityStubs and shutdown warnings. All eight audits balanced. Reload preserved 730 residents and 33 travellers, 763 in all. Hidden ritual warnings on load. Continue from this save. The build from day 30 also records food at founding.
- **Save anterior / Legacy test** · A cópia do teste roteirizado de `0a5820b` recarregou com 753/753. No XML já faltava `Human82202`, uma referência de parentesco de um personagem da Traders Guild. O aviso não apareceu no novo mundo ao dia 30. / Reloading the previous scripted test preserved 753/753. The old XML already lacked the target of a Traders Guild pawn's parent reference. This warning did not recur in the new world's day 30 reload.
- **Dia 60** · Mais 30 dias em 512 s, sem erros registrados. Auditoria 723 residentes + 37 em trânsito. As sete fundações desse período chegaram com 18,33 a 19,35 dias de comida. Houve uma campanha militar da IA. Dos quatro lugares abandonados, Nuselonikaeum e Raeve já estavam sem comida no dia 30. Todos os quatro residentes de Thiroven e cinco dos sete de Nuselonikaeum foram localizados em outras comunidades pelos IDs. A causa de cada abandono não foi isolada.
- **Day 60** · Continued for 30 days in 512 s with no logged errors. Audit counted 723 residents and 37 travellers. Seven settlements started with 18.33–19.35 days of food. One NPC campaign began. Two of the four abandoned towns were already out of food on day 30. Matching IDs located all four former Thiroven residents and five of seven Nuselonikaeum residents in other communities. Individual causes of abandonment remain uncertain.
- **Dia 120** · 25 auditorias corretas, contando as recargas dos dias 30, 60 e 120. A população fechou em 734 + 140 nascimentos − 119 mortes = 755 (706 residentes e 49 em trânsito). O censo passou de 92 para 100 comunidades, com 14 fundações, cinco abandonos e uma perda em combate. No dia 67, após o saque, Kemebwug ficou sem habitantes. Houve cinco campanhas da IA e um ataque contra o jogador. Na gravação, cinco avisos de memórias sociais de um prisioneiro apontavam para dois animais descartados. O save reabriu. A rotina diária passou a remover de prisioneiros apenas memórias sociais cujo personagem de referência foi descartado pelo jogo.
- **Day 120** · 25 balanced audits including three reloads. 734 + 140 births − 119 deaths = 755 (706 residents and 49 travellers). The census grew from 92 to 100 communities with 14 foundings, five abandonments and one settlement lost in battle (Kemebwug, day 67). There were five NPC campaigns and one raid against the player. Five save warnings concerned a captive's memories of two discarded animals. The save reloaded. Daily captive updates now remove social memories only when the referenced pawn has been discarded.

### Repetição com a correção / Retest · `test-runs/verify-captive`

- **PT-BR** · A DLL final repetiu os dias 61–120 em outra cópia do save do dia 60. Durou 793 s (4.540 TPS), 75 nascimentos, 59 mortes, nove fundações e dois abandonos. Ao salvar e recarregar, 720 residentes + 56 em trânsito = 776, com 105 comunidades. Save de 28.797.573 bytes. Sem erros de execução ou avisos das cinco referências descartadas. O prisioneiro continuou no arquivo. Os resultados variaram entre as duas execuções do mesmo ponto de partida. Não é possível atribuir a diferença demográfica à correção.
- **EN** · The final DLL replayed days 61–120 from a separate day 60 copy. 793 s (4,540 TPS), 75 births, 59 deaths, nine foundings and two abandonments. Saving and reloading preserved 720 residents and 56 travellers (776 total), with 105 communities. Save size 28,797,573 bytes. No runtime errors or warnings for the five discarded references. The captive remained in the save. Runs diverged from the same starting point, so the demographic difference cannot be attributed to the fix.

### Compatibilidade / Compatibility

O primeiro teste com os 56 mods adicionais concluiu o dia e salvou, mas falhou com seis erros de inicialização. As cópias antigas foram preservadas em `RimCiv-Backups/20261214-mods1` fora de `Mods`. O SteamCMD baixou as atualizações do Workshop. A lista pessoal não foi editada.

The first test with 56 extra mods saved after one day but failed with six startup errors. SteamCMD downloaded the Workshop updates below. Original packages remain outside Mods in the backup above. The player's mod list was left intact.

| Pacote / Package | Workshop ID | Motivo / Reason |
|---|---|---|
| Argonic Core | [2944251509](https://steamcommunity.com/sharedfiles/filedetails/?id=2944251509) | Erro / Error |
| Vanilla Factions Expanded – Medieval 2 | [3444347874](https://steamcommunity.com/sharedfiles/filedetails/?id=3444347874) | Erro / Error |
| Vanilla Races Expanded – Phytokin | [2927323805](https://steamcommunity.com/sharedfiles/filedetails/?id=2927323805) | Erro / Error |
| Vanilla Races Expanded – Sanguophage | [2963116383](https://steamcommunity.com/sharedfiles/filedetails/?id=2963116383) | Erro / Error |
| Vanilla Races Expanded – Saurid | [2880990495](https://steamcommunity.com/sharedfiles/filedetails/?id=2880990495) | Erro / Error |
| Vanilla Traits Expanded | [2296404655](https://steamcommunity.com/sharedfiles/filedetails/?id=2296404655) | Erro / Error |
| Vanilla Expanded Framework | [2023507013](https://steamcommunity.com/sharedfiles/filedetails/?id=2023507013) | Dependência compartilhada / Shared dependency |

- **PT-BR** · Após as atualizações a mesma lista de 64 entradas passou em um dia de teste com 803/803 pessoas e zero erros. Ainda há avisos do motor e do Map Mode Framework ao procurar GeologicalLandforms e ReGrowthCore. Logs locais em `test-runs/mods-1.7/test.log` e `test-runs/mods-1.7-updated/test.log`. Esse teste cobre inicialização, um dia e gravação. Ainda falta avaliar campanhas longas com esses mods.
- **EN** · The same 64 entries passed a one-day test after updates, with 803/803 people and zero errors. Engine warnings and Map Mode Framework notices for GeologicalLandforms and ReGrowthCore remain. This checks startup, one day and saving. Long campaigns with these extra mods remain untested.
