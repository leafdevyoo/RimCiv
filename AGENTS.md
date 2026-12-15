# RimCiv — Leaf Dev

## Continuidade (PT-BR)

Antes de editar, leia [docs/STATUS.md](docs/STATUS.md), confira `git status -sb`, o histórico e a branch remota. O projeto é o mod **RimCiv** (`rimciv.core`, MIT), em [leafdevyoo/RimCiv](https://github.com/leafdevyoo/RimCiv). Trabalhe em `teste-ia-1.7` durante a validação. Preserve `main`, `beta-comunidade` e alterações locais. Use a autenticação existente. Mantenha segredos, dados de conta e caminhos pessoais fora dos commits.

O VS Code e o ChatGPT devem usar a mesma pasta de desenvolvimento, a raiz indicada por `git rev-parse --show-toplevel` neste repositório. Confirme o endereço de `origin`, execute `git fetch origin` e compare `git rev-list --left-right --count HEAD...origin/teste-ia-1.7` (locais, remotos). Confira os commits e as edições pendentes antes de integrar. A pasta `RimCiv-Testes` é uma referência histórica somente para leitura. Edite o código na raiz oficial e trate `test-build-*`, `test-runs/` e as instalações em `Mods` como saídas ou ambientes de teste.

Após uma interrupção, confira os processos, o relatório, o log e o último save concluído antes de retomar. Se o log indicar falta de memória, verifique a margem de memória comprometida do Windows e o espaço livre no disco do sistema antes de iniciar o jogo novamente. Preserve o perfil que falhou e faça a nova tentativa em outro perfil descartável.

Após cada etapa, atualize **docs/STATUS.md** em português e inglês com a base, mudanças, evidências, limitações e próxima ação. Faça commits pequenos e reversíveis. Mantenha a arquitetura modular, a compatibilidade de saves e a documentação bilíngue. Priorize estabilidade e qualidade da simulação. Deixe decisões conceituais e avaliação da jogabilidade para o autor.

### Mundo vivo

- Cada habitante é um pawn real. Nascimentos sustentam o crescimento, migração transfere pessoas e mortes retiram indivíduos da população. Não crie reposições artificiais ou exércitos por pontos. Uma exceção configurável para saqueadores é apenas uma ideia futura.
- Produção, estoques, consumo, equipamento, trabalhadores e transporte limitam as decisões. Use os dados disponíveis. A IA deve responder a fome, perdas, ameaças, distância, acordos e oportunidades. Guerras plausíveis, derrotas e negociações fazem parte do jogo.
- Observe pequenas vilas, desertos, abastecimento das capitais e dependência das especializações. Avalie celeiros em terras férteis, minas perto de recursos e entrepostos nas rotas. Preserve a identidade dos nomes ao estudar nomes temáticos.
- Interceptações, ferimentos persistentes, necessidades individuais fora do mapa, muralhas físicas, oficinas e rebanhos do jogador e integração de todos os visitantes ficam para depois.

### Código e testes

- Consulte [docs/DESIGN.md](docs/DESIGN.md) e [docs/AI-TEST-1.7.md](docs/AI-TEST-1.7.md). Em `Source/RimCiv`, decisões envolvem `FactionStrategy`, `FactionPressure`, `Community*`, `ExpansionPlan`, `Band` e `BandBattle`. Integração e testes ficam em `RimCiv.csproj`, `RimCivMod`, `Patches`, `SelfTest` e `WorldStats`.
- Windows e PowerShell. Use `tools/build-ai-test.ps1` com o diretório do jogo e o Harmony da versão correspondente. A 1.6 usa net48 e Unity. A 1.7 usa .NET 10, UnityStubs, Waylith e Harmony 3. Mantenha os metadados públicos da beta até validação em jogo.
- Feche o jogo antes de instalar. Faça backup fora de Mods, confira o packageId e evite duplicatas. Use **somente perfis descartáveis** e cópias de saves de teste. Nunca altere campanhas, configurações ou lista pessoal de mods.
- Automatize compilação, instalação, teste, análise, correção, repetição e ZIP. Comece com Harmony, Core, DLCs oficiais instalados e RimCiv. Depois teste a lista real em perfil separado. Rim War e Economics & Demography são incompatibilidades conhecidas. Ausência de declaração de suporte não comprova falha. Use fontes oficiais ou confiáveis para atualizações.
- Teste 30, 60 e 120 dias e campanhas maiores quando necessário. Confira log do jogo e relatório, TPS, população inclusive em trânsito, nascimentos, mortes, fome, abandonos, expansão, comércio, guerras, pesquisa, tamanho e recarga do save. Separe cenários forçados de observações espontâneas. Registre só o que foi medido.

## Continuity (EN)

Read [docs/STATUS.md](docs/STATUS.md) and inspect Git before editing. Work on `teste-ia-1.7` during validation. Protect local changes, `main` and `beta-comunidade`. Use existing authentication, keep personal data private and make small reversible commits. Update the bilingual status after each step with evidence, limits and next actions. Keep code modular and saves compatible.

Use the same development folder in VS Code and ChatGPT, the root reported by `git rev-parse --show-toplevel` in this repository. Verify the `origin` URL, run `git fetch origin` and compare `git rev-list --left-right --count HEAD...origin/teste-ia-1.7` (local, remote). Review commits and pending edits before integration. Keep `RimCiv-Testes` as a read-only historical reference. Edit the official source tree and treat `test-build-*`, `test-runs/` and installations in `Mods` as outputs or test environments.

After an interruption, check running processes, the report, log and last completed save. After an out-of-memory error, check Windows commit headroom and free space on the system drive before restarting the game. Preserve the failed profile and retry in a new disposable profile.

Every resident is a real pawn. Grow through births, transfer migrants and account for deaths. Base faction decisions on actual people, supplies, transport, geography, technology and diplomacy. Watch small towns, deserts, capitals, trade routes and specialization. Allow consequential wars and peace. Prioritize stability over new features and leave design decisions and playtesting to the author.

Use the matching game and Harmony references for each build. Back up outside Mods and avoid duplicate packages. Run only in disposable profiles with test saves. Start with Harmony, Core, official DLCs and RimCiv, then test the actual mod list separately. Check game logs, audits, CSVs, performance and save round trips at 30, 60 and 120 days. Distinguish scripted scenarios from natural outcomes. A build alone cannot establish compatibility. See the linked guides and status for details.
