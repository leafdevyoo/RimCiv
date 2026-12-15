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
