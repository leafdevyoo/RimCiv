# IA experimental — 1.6 e 1.7 (2026-12-14)

Base da beta comunitária `ea4d9b4`. Consulte [STATUS.md](STATUS.md) para ver os testes da branch `teste-ia-1.7`. Gere um ZIP novo para testar o código atual. A DLL pública da 1.6 continua na versão da beta.

## Coleta local / Local decision log

**PT-BR** · Ative **Gravar estatísticas do mundo** antes da campanha. Em `RimCiv` ao lado de `Saves`,
o CSV por facção continua igual. `decisions-<semente>.csv` recebe lotes ao final do dia e ao salvar.
Desativar antes da gravação pode descartar o lote pendente. Os arquivos crescem com o mundo.
A coleta não inclui nomes de pawns. Registra nomes de comunidades e facções, inclusive os personalizados.
Use uma semente distinta por campanha para evitar misturar históricos.

**EN** · Enable world statistics before playing. The faction CSV is unchanged. A second file,
`RimCiv/decisions-<seed>.csv` next to Saves, appends batches at day end and on save.
Turning recording off before a flush can discard the pending batch. Files grow with the simulation.
Town and faction names, including custom ones, are recorded. Pawn names are omitted. Use distinct seeds.

`python tools/decision_report.py "decisions-brotherhood.csv"`

| Evento / event | Interpretação / interpretation |
|---|---|
| relief | Primeira barreira ao envio emergencial ou Sent. Dados anteriores à partida. / First emergency dispatch blocker or Sent. Pre-departure snapshot. |
| expansion | Primeiro impedimento, sorteio ou partida. Partida não confirma fundação. / First blocker, roll or departure. Departure does not establish founding. |
| immigration | Capacidade e comida projetadas após a chegada e migrantes a caminho. Chance somente se elegível. / Projected capacity and food including inbound people. Chance only for eligible towns. |
| dispatch | Saída de especialista, entreposto, rota entre aldeias, tributo ou comércio alimentar após carregar. / Loaded specialist, corridor, hamlet supply, tribute or food sale departure. |
| delivery | Nutrição efetivamente transferida em Supply ou Tribute. Estoque de destino antes da entrega. / Actual Supply or Tribute nutrition transferred. Pre-delivery destination stock. |
| barter | Diferença líquida de nutrição comestível na carga de mercadores que chegaram com comida. / Net edible nutrition removed from merchant cargo arriving with food. |

`needsRelief` indica menos de oito dias de estoque na avaliação, sem presumir pedido formal.
`NoRoll` indica sorteio sem sucesso. Somente decisões executadas geram linhas. O relatório agrupa
por sessão de jogo, cruza grupo e extremos da viagem em ordem de ticks e descarta ligações pendentes
ao voltar no tempo. Uma viagem aberta não comprova perda. Separar repetições antes de somar dias.
Não cobre todos os tipos de caravana, entregas diretas ao mapa do jogador ou todos os motivos de retorno.

`needsRelief` flags fewer than eight days of food at evaluation, not an explicit request.
`NoRoll` means an unsuccessful roll. Only executed checks produce rows. The report separates sessions
and matches group and endpoint IDs on a forward timeline. Rewinds clear open matches.
Unmatched dispatches do not establish losses. Separate replays before summing days.
Some caravans, player map deliveries and return causes are outside this log.

## Catálogo econômico / Economic catalog

`python tools/catalog_report.py "economy-axe.csv" --decisions "decisions-axe.csv"`

**PT-BR** · Use os arquivos da mesma campanha e troque `axe` pela semente. Ao fechar o primeiro dia com
estatísticas ativas, o jogo cria ou substitui `RimCiv/economy-<semente>.csv` naquela sessão. O relatório
lista o pacote de origem informado pelo jogo, tipo, identificador, classificação e detalhe. Patches de
outros mods podem ter alterado os dados. Com `--decisions`, o resumo inclui apenas a última sessão
presente no arquivo de decisões. Sem essa opção é possível analisar só o catálogo.

- `raw` pode pagar os básicos por valor. `manufactured` conta como bem de oficina. `protected` fica
  fora desse pagamento genérico. Uma receita explícita ainda pode pedir um item protegido.
- Culturas dependem de solo, fertilidade e estação. A domesticação depende de animais selvagens
  com frequência positiva no bioma. Um depósito candidato ainda depende da geologia local.
- `candidate` em uma receita indica custo, lote, era e trabalho representáveis. A oficina precisa de
  trabalhadores aptos, materiais e tempo. `equipmentPath` indica a análise separada de equipamentos.
  O arquivo detalha outras exclusões. Só entram receitas com produtos explícitos.
- `workshopStart` indica a receita paga. `workshopFinish` indica o produto de um lote concluído,
  inclusive após recarga. Os contadores são de eventos. Para unidades produzidas, confira `itemsMade`
  no CSV por facção, que inclui os demais trabalhos. `workshopMining` e `workshopCargo` indicam,
  respectivamente, extração com prioridade e carregamento do insumo. A entrega pode falhar.
- `starts` usa o pacote da receita. `completions`, `mining` e `loads` usam o pacote do item.
  `(unmatched)` indica identificador ausente no catálogo atual. Os resultados não certificam mods.

**EN** · Use files from the same campaign and replace `axe` with the seed. At the first daily close with
statistics enabled in each session the game creates or replaces `RimCiv/economy-<seed>.csv`. Rows contain
the game's source package, kind, definition name, classification and detail. Patches may come from other
mods. With `--decisions`, the summary uses only the latest session in that file. Omit it for catalog only.

- `raw` can fund staple goods by value. `manufactured` counts toward workshop stock. `protected` is
  excluded from generic payment. An explicit recipe can still require a protected item.
- Crops depend on soil, fertility and season. Taming requires positive wild animal frequency in that
  biome. Candidate deposits still depend on local geology.
- Recipe `candidate` indicates representable cost, batch, era and work. Skilled labor, inputs and
  time remain necessary. `equipmentPath` indicates separate equipment handling. See individual rows
  for other exclusions. Only bills with explicit products are listed.
- `workshopStart` records the paid recipe. `workshopFinish` records the completed batch's product,
  including after reload. Counts are events. For units see faction `itemsMade`, which includes other
  workshop jobs. `workshopMining` and `workshopCargo` record prioritized extraction and loading.
  Delivery can still fail.
- `starts` uses recipe ownership. `completions`, `mining` and `loads` use item ownership.
  `(unmatched)` means the current catalog lacks that definition. Results do not certify mods.

## Diagnóstico de abastecimento / Food supply diagnostics

`python tools/economy_report.py "stats-brotherhood-demography.csv" --days 120`

**PT-BR** · Passe o caminho do CSV gerado por “Gravar estatísticas do mundo”. O relatório só lê o arquivo.
Usa os últimos dias disponíveis, substitui dias repetidos na recarga e ignora uma linha final incompleta.
O relatório conta dias com ao menos uma comunidade com `hungryDays` positivo. Na comunidade esse
contador sobe um dia quando o estoque não cobre o consumo e cai um por dia de alimentação suficiente,
até zero. Pode continuar positivo durante a recuperação. Uma alta entre avaliações consecutivas da mesma
vila sinaliza nova falta. As colunas de 15 e 30 dias comparam estoque e consumo agregados nesses dias.
Isso não comprova que exista um fornecedor ao alcance.
`recordedSupplySent` soma o campo histórico de despachos, que não cobre todo socorro emergencial nem atesta entregas.

No Censo → Abastecimento, confira a busca, filtro, rolagem, salto ao mapa e textos em ambas as línguas.
A última decisão é do **doador**. Socorro requer excedente sobre a reserva sazonal, seis trabalhadores
fora da guarnição e intervalo de dez dias. Procura falta abaixo de oito dias na mesma camada, a menos
de 35 tiles, com rota e facção ou tratado compatível. Até dois carregadores levam o menor valor entre
a falta descontadas as cargas em trânsito, o excedente e a capacidade de transporte. O mínimo é uma
unidade de nutrição. A coluna em trânsito inclui Supply e Tribute diretos, sujeitos a perdas.
Após recarregar, aguarde a avaliação diária. Comércio, entrepostos e especialistas têm regras próprias.

**EN** · Pass the CSV path from world statistics. This read-only report uses the latest available days,
replaces replayed days and skips a partial trailing row. Hunger days count days with at least one town
whose `hungryDays` counter is positive. The counter rises by one when stores cannot cover consumption
and falls by one on adequately fed days, down to zero. It can stay positive during recovery. An increase
between consecutive checks for the same town indicates a new shortfall. The 15/30-day columns compare
aggregate stock to demand on those days. They cannot establish reachability.
Recorded supply dispatches omit some emergency relief and do not prove delivery.

Check search, filters, scrolling, map jumps and both languages in Census → Food supply. The last decision
belongs to the **sender**. Relief requires surplus above seasonal reserves, six non-garrison workers
and a ten-day cooldown. It looks for a reachable town below eight days, on the same layer, less than
35 tiles away, in the same faction or with an eligible treaty. Up to two porters take the smallest of
the remaining shortfall, surplus and carrying capacity. Minimum load is one nutrition. Inbound includes
direct Supply and Tribute loads, which can suffer losses. Allow a daily check after reloading.
Trade, corridors and specialists have their own rules.

## Demografia experimental / Experimental demography

**PT-BR** · Em Configurações do mod, a referência inicial afeta a geração fundadora. O limite mundial
vem ligado (12 por comunidade). Desligar pode elevar o uso de memória, aumentar o save e reduzir TPS.
Reativar preserva todos. O primeiro nascimento bloqueado em cada intervalo de dez dias gera um aviso.
O Censo inclui viajantes e ausentes. As opções do mod valem também para campanhas existentes.

A intensidade padrão da imigração externa é 100%. Zero desliga, 300% triplica as chances. Aldeias do jogador
exigem adesão, colônias jogáveis ficam fora. A simulação avalia comunidades habitadas uma vez por dia.
Após reservar lugar e comida para migrantes internos a caminho e um novo adulto, a comunidade precisa
manter sua reserva sazonal, ter bem-estar de pelo menos 45% e estar sem fome. Conflito registrado até
cinco tiles na mesma camada ou mapa local aberto bloqueia a chegada por cinco dias. A pontuação de paz
se recupera em 30 dias. Nenhum bônus por perdas, riqueza do jogador ou guerra em outra região.

A qualidade local pondera paz (30%), alimento (25%), bem-estar (20%), estoque por habitante (15%) e
vagas (10%). A prosperidade salva começa em zero e cobre 6% da distância até uma qualidade melhor por
dia ou 25% até uma pior. Em crise ou sem vagas cai 35%. A chance diária é 1,8% × intensidade × prosperidade
× qualidade, limitada a uma chegada por comunidade por dia. Uma chegada reduz a prosperidade em 80%.
Esses parâmetros são experimentais. A entrada externa cria um adulto da facção sem equipamento inicial.
A migração entre comunidades movimenta habitantes existentes.

**EN** · The initial reference controls founding generation. The optional world cap defaults to 12 times
the current number of settlements, including travelers and absentees. Disabling it can increase memory
and save size and lower TPS. Re-enabling it keeps everyone. Blocked births notify at most once per ten days.
Mod settings apply to existing worlds too. External immigration defaults to 100% (0 disables, 300% triples
the rate). Player hamlets are opt-in. Playable colonies are excluded.

Once per day, occupied towns reserve capacity and seasonal food for inbound migrants and one additional
adult. Hunger, wellbeing below 45%, a local map in use or a recorded clash within five tiles on the same
layer in the last five days prevent arrivals. Peace recovers over 30 days. Local quality weighs peace (30%),
food (25%), wellbeing (20%), per-person stock value (15%) and room (10%). Saved prosperity starts at zero,
moves 6% toward a higher score or 25% toward a lower one daily and drops by 35% when ineligible.
Daily probability is 1.8% × rate × prosperity × quality. One successful arrival creates one unequipped adult
of the faction and reduces prosperity by 80%. No scaling with player progress or casualties.
Internal migration moves existing people. All tuning is experimental.

- `-Unlimited` desliga o limite nesta execução / disables the cap for this run.
- `-CapPerTown 4` testa um limite baixo / tests a low cap.
- `-NoImmigration` desliga imigração externa / disables external immigration.
- `stats-*-demography.csv` separa os novos dados dos arquivos anteriores / keeps new rows separate from old schemas.
  `externalImmigrants` conta entradas externas, `internalArrivals` chegadas em missão Migrate,
  `immigrationEligibleTowns` elegibilidade local antes do limite global e `birthsBlockedByCap` sorteios
  de nascimento barrados / external arrivals, Migrate arrivals, local eligibility before the cap, and blocked birth rolls.

## Mudanças
- Ataques NPC contra assentamentos: estimativa de poder com os mesmos fatores do combate simulado (habilidades, armamento, armadura, tecnologia, muralhas e ajuda já presente). Cautela aumenta após perdas; temperamento ainda influencia. Não é previsão garantida de vitória nem substitui combate em mapa.
- Recrutamento conta adultos elegíveis, preserva mão de obra e aumenta reserva no inverno.
- Expedições de fundação preservam trabalhadores e comida no assentamento de origem; descontam tempo estimado de viagem da comida dos colonos.
- Necessidade alimentar da facção é ponderada pelo consumo real.
- Pesquisa perde prioridade proporcionalmente à escassez local. As políticas do jogador não mudam.
- As especializações consideram o estoque necessário para cobrir o consumo de cada assentamento durante a reserva sazonal. A busca de terras verifica a mão de obra e a reserva da origem antes de percorrer os locais.
- Colonos consomem provisões ao viajar, inclusive no descanso noturno. Se o estoque acabar antes de chegar, voltam. O CSV registra a fundação quando o assentamento é criado.
- A formação de territórios em terra exclui bases orbitais. O jogo decide a posição das bases espaciais.

## Compilação
Instale SDK .NET 10 para 1.7 e use Harmony 3 da instalação 1.7; para 1.6 mantenha DLLs e Harmony correspondentes. O projeto usa net10.0 e UnityStubs/Waylith na 1.7, net48 e UnityEngine na 1.6. Script gera ZIP local novo sem copiar DLL antiga ou bibliotecas do jogo. About.xml público permanece 1.6; o ZIP local recebe indicação experimental para a versão escolhida.

Exemplo (PowerShell, ajuste caminhos):
```powershell
.\tools\build-ai-test.ps1 -Version 1.7 -RimWorldDir "C:\Games\RimWorld" -HarmonyDll "C:\Games\RimWorld\Mods\Harmony\1.7\Assemblies\0Harmony.dll"
```
Referências: https://rimworldwiki.com/wiki/Modding_Tutorials/RimWorld_1.7_Mod_Updates e https://github.com/pardeike/HarmonyRimWorld.

## Testes em perfil isolado

Feche o jogo, guarde o mod anterior fora de `Mods` e instale somente a pasta `RimCiv` do ZIP. Não abra campanhas pessoais. Ajuste os caminhos. Cada teste novo começa em uma pasta vazia ou nova. O exemplo observa o mesmo mundo por 30, 60 e 120 dias acumulados e recarrega o último save.

```powershell
$game = 'C:\Games\RimWorld'
$data = Join-Path $PWD "test-runs\world-$(Get-Date -Format yyyyMMdd-HHmmss)"
.\tools\selftest.ps1 -RimWorldDir $game -DataDir $data -Observe -Days 30
.\tools\selftest.ps1 -RimWorldDir $game -DataDir $data -Load -LoadDays 30
.\tools\selftest.ps1 -RimWorldDir $game -DataDir $data -Load -LoadDays 60
.\tools\selftest.ps1 -RimWorldDir $game -DataDir $data -Load
```

- `-Observe` mantém o jogo e a IA sem os eventos forçados do autoteste. Sem essa opção, um mundo novo recebe cenários de integração que alteram recursos, população, pesquisa e conflitos. Use um perfil diferente por modo.
- `-Load` usa a configuração desse teste, arquiva os arquivos anteriores em `before-*` e compara a contagem com a última auditoria final. `-LoadDays` informa dias **adicionais** e substitui o save de teste ao concluir. Os rótulos `dayN` recomeçam a cada execução. O CSV mantém o dia do mundo.
- Na 1.7 o script usa `RimWorld.exe -headless`. Waylith grava o log global em `Logs/Player.log`, mesmo com dados separados. O script preserva os logs anteriores e confere o PID antes de copiar o atual para `test.log`. Na 1.6 usa `RimWorldWin64.exe`.
- Confira `rimciv_selftest.txt`, `test.log`, `RimCiv/stats-*.csv` e `Saves/rimciv_selftest.rws`. A auditoria soma a população inicial, criações e entradas e subtrai mortes e saídas. O resultado deve coincidir com residentes, grupos em trânsito e pessoas ausentes. Verifique avisos mesmo quando o script terminar com sucesso.
- Para testar outros mods depois do teste isolado, use `-ModsFrom` com uma lista salva `.rml` ou `ModsConfig.xml` em **novo perfil**. O script lê a lista sem editá-la. Não combine RimCiv com Rim War ou Economics & Demography.

## Checklist de validação
1. Compilar nas duas versões; verificar erros de API, startup, Harmony e aba Censo/Exército, mapa, texturas e botões.
2. Cópia de campanha 1.6: carregar no 1.7, avançar dia, salvar e recarregar. Começar mundo novo também.
3. Testar aldeia com poucos adultos e muitos dependentes; garantir que não envia colonos sacrificando reservas.
4. Testar facção tribal sem armamento contra capital equipada/fortificada e inverso; observar guerra quando há força suficiente.
5. Comparar facção com fome e capital abastecida: produção, pesquisa, muralhas. Verificar se crescimento não ficou travado.
6. Testar fundação em desertos e longas rotas; verificar comida na partida e chegada. Verificar cidades regionais.
7. Comparar 60 dias e um ano com mesma seed e configurações: população, mortos, fome, colapsos, guerras, assentamentos e pesquisa. Ativar CSV. Usar cópia do save.
8. Executar os cenários de integração e conferir o consumo nas expedições. Separar as medições de equilíbrio feitas com `-Observe`.
9. Testar raids do storyteller e guerra contra jogador separadamente: lógica de alvo por poder vale para NPC contra assentamento, não prevê combate da colônia do jogador.
10. Se houver regressão, enviar Player.log e CSV e manter beta-comunidade intacta.

O plano de viagem estima a rota. Os colonos gastam comida pelo tempo efetivo de viagem. Ainda pode haver fome e derrotas. O formato do save foi preservado. Os parâmetros de equilíbrio continuam experimentais.

## English · Experimental AI and validation

Build the current branch with the first PowerShell example and the matching game and Harmony DLLs. Use .NET 10 and Harmony 3 for 1.7, net48 and the matching Unity references for 1.6. Close the game, back up the previous mod outside `Mods` and install one copy from the new ZIP. Keep personal saves separate. See [STATUS.md](STATUS.md) for measured results.

NPC strategy considers combat strength, recent losses, eligible adults, seasonal food needs and labor at home. Food shortages reduce research time. Settlers consume real provisions while travelling and return if they run out. Ground territory calculations exclude orbital settlements.

The four commands above observe a new world through days 30, 60 and 120 and check the final reload. `-LoadDays` adds days to the latest test save. Each reload archives the previous files, compares the population against the prior audit and starts a new session. Check `test.log`, `rimciv_selftest.txt`, daily CSVs and save size. The 1.7 runner uses headless mode and archives Waylith logs. Running without `-Observe` on a new profile injects scenarios for integration checks. Keep those results separate from balance data. Use `-ModsFrom` with a saved mod list in a new profile after isolated testing. Check UI, world map and player interactions manually.
