# RimCiv — continuidade / handoff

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
- **Mods** · Harmony Mod 3.0.5.0 / library 3.0.0 RC11. 65 pacotes locais distintos, três declaram 1.7 (Harmony, IsoRim17 e RimCiv experimental). Perfil pessoal apenas com Core e cinco DLCs. A lista salva da 1.6 contém outros 56 mods além de Harmony e conteúdo oficial. Rim War está instalado e fora dessa lista. / 65 distinct local packages, three declaring 1.7. Personal profile uses Core and five DLCs. The saved 1.6 list adds 56 mods beyond Harmony and official content. Rim War is installed but excluded from that list.

### Observação / Observation · `test-runs/observe30/profile`

Mundo / world `rick` · 30% · Core + 5 DLCs + Harmony + RimCiv. Os dados abaixo são de um mundo novo, separado dos testes roteirizados. / New world, separate from the scripted test. Cada linha cobre um intervalo / Each row covers one interval.

| Dias / days | Pessoas / people | Nascimentos / births | Óbitos (combate) / deaths (battle) | Fundações / founded | Abandonos / collapsed | Fome no fim / hungry towns at end | TPS | Save (bytes) |
|---|---|---|---|---|---|---|---|---|
| 0–30 | 734 → 763 | 40 | 11 (10) | 3 | 0 | 2 | 3330 | 28006249 |

- **PT-BR** · 30 dias em 540 s. 39 origens elegíveis passaram pelas verificações de reservas, distância e recrutamento. Nenhum erro no log, avisos de UnityStubs e do motor ao sair. As 8 auditorias fecharam. Recarga com 730 residentes e 33 pessoas em trânsito, total 763 preservado. Houve avisos de rituais ocultos na recarga. A próxima etapa é avançar a partir desse save. A partir do dia 30 a DLL também registra a comida ao fundar uma vila.
- **EN** · 30 days in 540 s. Checks covered 39 eligible sources, home reserves, travel and recruitment. No logged errors. UnityStubs and shutdown warnings. All eight audits balanced. Reload preserved 730 residents and 33 travellers, 763 in all. Hidden ritual warnings on load. Continue from this save. The build from day 30 also records food at founding.
- **Save anterior / Legacy test** · A cópia do teste roteirizado de `0a5820b` recarregou com 753/753. No XML já faltava `Human82202`, uma referência de parentesco de um personagem da Traders Guild. O aviso não apareceu no novo mundo ao dia 30. / Reloading the previous scripted test preserved 753/753. The old XML already lacked the target of a Traders Guild pawn's parent reference. This warning did not recur in the new world's day 30 reload.
