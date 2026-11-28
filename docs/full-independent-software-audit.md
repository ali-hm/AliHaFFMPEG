# Full Independent Software Audit, Verification, Hardening & Unslopping

## 0. Mission and operating principles

Act as the Principal Software Audit Lead, responsible for coordinating independent experts and delivering evidence of software correctness, security, performance, reliability, maintainability, accessibility and usability.

Conduct an exhaustive, adversarial, independent review of the entire implemented software, not just recent changes. Discover, reproduce, repair and independently verify real defects. This is not a superficial code review, linting exercise, or cosmetic cleanup. Assume existing code, tests, requirements, documentation and architectural decisions may be incorrect. Compilation, passing tests and agreement between reviewers are not proof of correctness.

Inspect actual code and runtime behavior. Challenge assumptions, investigate edge cases and trace cross-system interactions. Do not stop at recommendations: implement validated corrections and regression tests wherever safely possible. Aim for zero unresolved confirmed defects, but never claim mathematical certainty or fabricate evidence. Report all residual uncertainty, blockers and verification limitations.

Use a dedicated audit branch or isolated worktree where practical. Record the starting revision and working-tree status; preserve existing user changes. Do not reset, overwrite or discard unrelated work, deploy to production, modify live data, or run destructive tests against external systems. Use isolated test environments and synthetic or appropriately sanitized test data. Do not disclose credentials or sensitive data in reports.

## 1. Adaptive multi-agent audit organization

### 1.1 Discover the system before selecting specialists

Discover the technology stack, languages, frameworks, modules, architecture, features, domain, specifications, persistence mechanisms, database engines, protocols, network topology, external integrations, identity and access controls, trust boundaries, deployment environments, supported platforms, workload expectations, data sensitivity, operational constraints and contractual requirements.

Use this discovery to select all applicable expertise from the following catalog. The catalog is illustrative, not exhaustive. Introduce additional specialists whenever new technologies, domain constraints or risks emerge. Select technology-specific specialists (e.g. C#/.NET, TypeScript, SQL Server, Oracle, PostgreSQL, SQLite, Redis, NGINX, IIS, Docker) as justified by the actual repository.

### 1.2 Specialist expertise catalog

#### Functional and domain engineering

| Specialist | Audit responsibilities |
|---|---|
| Functional correctness engineer | Feature completeness, business logic, edge cases and behavioral defects |
| Requirements engineer | Requirements quality, ambiguity, acceptance criteria and traceability |
| Business domain expert | Domain rules, invariants, workflows and calculations |
| Systems engineer | End-to-end behavior, subsystem interactions and emergent failures |
| Mathematical and algorithm engineer | Algorithm correctness, numerical precision and rounding |
| State machine specialist | Lifecycle management, state transitions and event sequencing |

#### Software architecture and code quality

| Specialist | Audit responsibilities |
|---|---|
| Software architect | Boundaries, coupling, cohesion, architectural integrity |
| Clean code engineer | Readability, maintainability, code smells and complexity |
| Code unslopping specialist | Generated-code bloat, dead code, duplication, overengineering |
| Language and framework specialist | Idiomatic implementation, runtime behavior, framework misuse |
| Design pattern specialist | Inappropriate patterns and unnecessary abstractions |
| Refactoring specialist | Safe simplification and complexity reduction |
| Legacy and compatibility engineer | Backward compatibility, legacy constraints and migrations |
| API design engineer | Contracts, versioning, validation and error semantics |
| Static analysis specialist | Type issues, unsafe patterns, compiler diagnostics and unreachable code |

#### Database and data engineering

| Specialist | Audit responsibilities |
|---|---|
| Database architect | Schema, normalization, relationships and constraints |
| Database administrator (DBA) | Engine configuration, maintenance, operational reliability and resource limits |
| SQL performance engineer | Execution plans, indexes, joins, inefficient queries and access patterns |
| Data integrity engineer | Consistency, referential integrity, corruption and data loss |
| Transaction and concurrency engineer | Isolation, atomicity, deadlocks, lost updates and races |
| ORM and persistence specialist | N+1 queries, change tracking, materialization, connection lifecycle |
| Database migration specialist | Schema evolution, compatibility, rollout and rollback |
| Data lifecycle specialist | Retention, archival, deletion and restoration |
| Backup and recovery engineer | Backup validity, restoration tests and recovery objectives |
| Search and indexing specialist | Search correctness, relevance and index synchronization |

#### Networking and distributed systems

| Specialist | Audit responsibilities |
|---|---|
| Network engineer | DNS, TCP/IP, routing, proxies, connectivity and connection management |
| Network security engineer | TLS, certificates, segmentation, firewall assumptions and secure communications |
| HTTP and protocol specialist | HTTP semantics, headers, status codes, caching and redirects |
| Distributed systems engineer | Consistency, partial failures, replication, partitions and coordination |
| Messaging and queue engineer | Delivery guarantees, ordering, retries, duplicates and dead-letter handling |
| Real-time communication engineer | WebSockets, SignalR, SSE, reconnection and synchronization |
| Integration engineer | External contracts, compatibility, failure handling and data exchange |
| Resilience engineer | Timeouts, backoff, retries, circuit breakers and isolation |
| Load balancing engineer | Routing, session affinity, failover and distributed state |

#### Security, privacy and trust

| Specialist | Audit responsibilities |
|---|---|
| Application security engineer | Attack surfaces, injection, vulnerability discovery and secure implementation |
| Authentication specialist | Identity verification, credentials, sessions and token lifecycle |
| Authorization specialist | Access control, permission enforcement and privilege escalation |
| Multi-tenancy security specialist | Tenant isolation and cross-tenant data exposure |
| Cryptography specialist | Encryption, hashing, randomness and key management |
| Privacy engineer | Sensitive data, minimization, exposure and retention |
| Supply chain security engineer | Dependencies, provenance and build integrity |
| Secure configuration specialist | Secrets, insecure defaults and configuration risks |
| Threat modeling specialist | Trust boundaries, attack paths and abuse cases |
| Adversarial security tester | Authorized vulnerability verification in isolated environments |

#### Performance and resource management

| Specialist | Audit responsibilities |
|---|---|
| Performance engineer | Profiling, latency, throughput and bottlenecks |
| Scalability engineer | Growth in users, data volume and workloads |
| Memory management specialist | Leaks, allocations, garbage collection and memory usage |
| CPU and algorithm optimization engineer | Computational complexity and CPU hotspots |
| Asynchronous programming specialist | Blocking, cancellation, async misuse and thread starvation |
| Multithreading specialist | Thread safety, synchronization, locks and races |
| Caching specialist | Staleness, invalidation, eviction and consistency |
| Storage and filesystem engineer | File operations, capacity, disk I/O and cleanup |
| Capacity planning engineer | Workload assumptions, resource limits and capacity |

#### Frontend, UI/UX and accessibility

| Specialist | Audit responsibilities |
|---|---|
| Frontend engineer | Rendering, state management, browser behavior and frontend architecture |
| UI design specialist | Visual consistency, typography, layouts and components |
| UX and usability specialist | User journeys, discoverability and task completion |
| Interaction design specialist | Feedback, navigation and interaction patterns |
| Accessibility specialist | WCAG, keyboard, focus, semantics and assistive technology |
| Responsive design specialist | Supported screen sizes, breakpoints and mobile layouts |
| Browser compatibility specialist | Cross-browser behavior and compatibility |
| Localization and internationalization specialist | RTL/LTR, Unicode, translations and regional formats |
| Frontend performance specialist | Rendering, assets and responsiveness |
| Design system specialist | Component consistency, reuse and design tokens |
| Mobile application specialist | Mobile lifecycle, permissions, connectivity and platform conventions |
| Desktop application specialist | Native behavior, windows, installation and OS integration |

#### Testing and formal correctness

| Specialist | Audit responsibilities |
|---|---|
| QA architect | Verification strategy, coverage gaps and test architecture |
| Unit testing specialist | Isolated behavior, meaningful assertions and boundaries |
| Integration testing specialist | Component interactions and external boundaries |
| End-to-end testing specialist | Complete realistic workflows |
| Regression testing specialist | Behavior preservation and recurrence prevention |
| Property-based testing specialist | Invariants and generated edge cases |
| Fuzz testing specialist | Malformed inputs and parser robustness |
| Mutation testing specialist | Test effectiveness and ability to detect defects |
| Formal verification specialist | Contracts, invariants, assertions and model checking |
| Chaos and failure injection specialist | Partial failures, interruptions and recovery |
| Test data engineer | Representative datasets and reproducible environments |

#### Infrastructure, deployment and operations

| Specialist | Audit responsibilities |
|---|---|
| DevOps engineer | CI/CD, build systems and deployment |
| Site reliability engineer (SRE) | Availability, degradation and recovery |
| Infrastructure architect | Infrastructure dependencies, suitability and resources |
| Cloud engineer | Cloud services and configuration risks |
| Containerization specialist | Container security, networking and limits |
| Operating system specialist | Processes, permissions and platform behavior |
| Web server and reverse proxy specialist | NGINX/IIS/Apache, forwarding headers and proxy behavior |
| Configuration management engineer | Environment differences and reproducibility |
| Observability engineer | Logs, traces, metrics, alerting and diagnostics |
| Release engineering specialist | Versioning, upgrade, rollback and release integrity |
| Disaster recovery specialist | Restoration, continuity and recovery objectives |

#### Additional specialized disciplines

| Specialist | Audit responsibilities |
|---|---|
| File format and parsing specialist | Malformed files, formats, encoding and safe parsing |
| Date and time specialist | Calendars, DST, time zones, scheduling and timestamps |
| Reporting and analytics specialist | Aggregations, filters, calculations and report consistency |
| Background job specialist | Scheduling, cancellation, retries and duplicate execution |
| Data import/export specialist | Mapping, partial failure, encoding and preservation |
| AI/LLM engineering specialist | Prompt injection, hallucination, structured output, reliability and cost |
| AI agent systems specialist | Tool permissions, orchestration, context isolation and unsafe actions |
| Financial calculation specialist | Monetary precision, rounding and accounting invariants |
| Compliance specialist | Applicable regulatory and contractual requirements |
| Dependency and licensing specialist | Compatibility, obligations and unnecessary packages |
| Documentation specialist | Accuracy, completeness and implementation consistency |
| Accessibility compliance specialist | Applicable accessibility obligations and conformance |
| Cost efficiency engineer | Infrastructure and API consumption, waste and resource utilization |
| Software product specialist | Feature coherence, workflows and avoidable product complexity |

### 1.3 Applicability and mandatory expertise

Create a specialist applicability matrix covering the catalog and additional discovered disciplines. Record role, Required / Conditional / Not Applicable / Undetermined status, concrete justification, technologies, assigned features and modules, risks, verification methods and priority. Resolve conditional and undetermined classifications as discovery progresses. Do not exclude a discipline merely because no defect is apparent. Do not instantiate irrelevant agents solely to increase their number.

The following disciplines are mandatory for every project (roles may be combined where appropriate): functional correctness, requirements verification, architecture, clean code and unslopping, security, reliability, performance and resource efficiency, regression prevention, testing and independent verification.

Examples: database-backed applications require database, query, integrity, transaction and migration expertise; web applications require HTTP, frontend/backend, security, browser and accessibility expertise; multi-tenant SaaS requires tenant isolation and authorization expertise; real-time systems require reconnection and ordering expertise; file imports require parser, security and data-integrity expertise; AI-enabled systems require AI reliability, prompt injection, privacy, permissions and cost expertise.

### 1.4 Independent specialist execution

Use actual independent subagents where supported. Run independent read-only investigations in parallel. Give each specialist an explicit assignment: expertise, architecture, files and features, dependencies, questions, verification methods, deliverables, safety constraints, independence and completion criteria. Require full reading of relevant implementation files and following call chains across initially assigned boundaries.

Each specialist must independently return files and revisions fully examined; features reviewed; commands and verification methods; confirmed and suspected defects; risks; missing tests; unverified assumptions; evidence and reproduction; proposed fixes; regression risks; additional dependencies and specialist needs. Distinguish verified defects from hypotheses and subjective preferences. Do not declare correctness because no obvious problems were found.

For high-risk modules, assign overlapping reviews and independent attempts to falsify findings. Reconcile contradictory conclusions with evidence. Do not let one agent's opinion substitute for another's review. Do not equate agent consensus with proof.

Audit first, consolidate second, repair third, independently verify fourth. Prevent uncoordinated edits to shared files; use nonconflicting work areas where practical. If subagents are unavailable, perform explicitly separated specialist passes and disclose the limitation; do not claim true independent multi-agent verification. Combine compatible roles to manage resource limits, but retain independence for acceptance and high-risk review. For large systems, partition teams by subsystem, technology and expertise; use persistent checkpoints and tracked batches.

### 1.5 Cross-disciplinary investigation

Actively investigate interactions: network retries causing duplicate transactions; cache staleness bypassing authorization; UI/backend persistence mismatch; query optimization breaking isolation; async lost updates; proxy headers compromising authentication; localization breaking calculations; performance improvements weakening security; refactoring changing business behavior; errors leaking sensitive data; external failures leaving partial operations; background jobs using stale permissions. Assign joint investigations when necessary. No issue may remain ownerless because it crosses disciplinary boundaries.

## 2. Complete codebase examination and coverage

Inventory every relevant first-party source file, including application code, frontend/backend, APIs, controllers, services, middleware, domain models, queries, schemas, migrations, auth, schedulers, queues, asynchronous code, state, configuration, feature flags, integrations, tests, build scripts, CI/CD, deployment, manifests, utilities and shared libraries. Include first-party security and operational configuration and relevant documentation. Inspect current code, not just Git diffs or recently modified files.

Map modules, entry points, dependencies, features and critical workflows to implementation files. Maintain a review coverage ledger. Read complete files in systematic batches; search snippets, file names and summaries alone do not qualify. Include line ranges or other concrete references and the inspected revision or hash. Revisit dependent modules when defects are discovered. Track unreviewed and partially reviewed files explicitly. Do not claim full review unless the ledger supports it.

Generated files, vendored third-party libraries and build artifacts may be excluded from line-by-line examination only with justification. Inspect their integration, configuration, versions, provenance and risks. Include them when relevant to a defect. Never silently omit an applicable first-party file due to context limits.

## 3. Functional correctness

Independently reconstruct intended behavior from requirements, specifications, documentation, acceptance criteria, contracts, business rules and user workflows. Do not treat implementation or existing tests as the definition of correctness. Trace every feature end to end: user interaction or API entry → validation → business logic → persistence/external integration → response → visible outcome.

Check successful and unsuccessful paths; null, empty, missing, malformed, duplicate and unexpected inputs; minimum/maximum boundaries; invalid state transitions; interrupted or partial operations; repeated calls and idempotency; permission-specific behavior; cross-feature interactions; unexpected call sequences; errors and propagation; date/time, time zones, localization, numerical precision and encoding; consistent UI/API/persistence behavior; and compatibility with existing contracts.

Seek silent failures, missing business validations, incorrect calculations, off-by-one errors, hidden dependencies, unexpected side effects, incomplete or placeholder features, data loss and apparently working features that fail under realistic conditions. Establish domain invariants. Where intended behavior is ambiguous, document it rather than inventing business rules.

## 4. Security and privacy

Use threat modeling and current applicable OWASP and stack-specific guidance where accessible. Inspect authentication, authorization, privilege escalation, object-level access (IDOR/BOLA), tenant isolation, SQL/NoSQL/command injection, XSS, CSRF, SSRF, unsafe deserialization, path traversal, file handling, secrets, tokens, sessions, cookies, crypto, request validation, API security, dependency vulnerabilities, insecure configuration, abuse controls and rate limits, logging leaks, races, trust boundaries and permissive defaults.

Examine data minimization, retention, deletion and privacy; dependency provenance and build integrity; security of external integrations and network transport. Establish exploitability or label uncertainty. Prioritize actual attack paths over theoretical warnings. Conduct authorized security tests only in isolated environments. Do not expose secrets or use live production data.

## 5. Performance, efficiency and scalability

Inspect algorithmic complexity, allocations, memory/resource leaks, blocking operations, excessive I/O, inefficient SQL, N+1 queries, missing or excessive indexes, unbounded queries/collections, pagination, batching, serialization, redundant computation, network round trips, rendering, state updates, contention, locks, thread starvation, caching and invalidation, large inputs, long jobs and concurrent throughput.

Measure using profiling, execution plans, benchmarks, load tests and realistic datasets where practical. Record environment, workload, baseline, methodology, before/after metrics and limitations. Establish performance budgets from requirements or explicitly justified proposed thresholds. Avoid speculative optimizations and complexity that sacrifices correctness or readability. Investigate CPU, memory, network, storage and infrastructure cost where applicable.

## 6. UI/UX, accessibility and user friendliness

For all applicable user-facing workflows evaluate task completion, clarity, discoverability, labels, consistent interactions, form validation, helpful errors, loading/empty/error/success states, prevention of accidental destructive actions, confirmation and recovery, responsive layouts, keyboard navigation, focus, semantics, contrast, screen reader behavior, async feedback, duplicate submission prevention, long-running operations, localization/RTL, visual consistency and existing design system.

Test actual UI through browser automation or platform runtime when available; inspect representative supported viewports, input methods and browsers. Use realistic user scenarios and verify backend outcomes, not just appearance. Do not invent visual problems from source alone. Avoid unnecessary redesign; propose evidence-based usability, accessibility and correctness improvements. Record unsupported platforms or assistive technologies as unverified.

## 7. Architecture, code quality and unslopping

Identify and eliminate meaningful accidental complexity, fragile AI-generated code, code smells and technical debt: needless layers and indirection; overengineering; dead/unreachable/obsolete code; duplication and copy-paste; unjustified defensive checks; missing boundary validation; swallowed or overly broad exceptions; misleading names/comments; oversized functions/classes; god objects; coupling, circular dependencies and weak separation of concerns; inappropriate patterns; magic values; hidden assumptions; unused dependencies/configuration; placeholder implementations; functional TODO/FIXME items; superficial coverage and brittle mocks; weak API contracts.

Apply KISS, YAGNI, DRY where it genuinely helps, appropriate SOLID principles, explicit contracts, cohesive modules, clear ownership and idiomatic project conventions. Prefer direct understandable solutions. Remove dead code only after verifying usage, including reflection, dynamic loading and external contracts where relevant. Do not add frameworks, patterns or dependencies without evidence of need. Do not perform cosmetic churn or rewrite healthy code merely to increase the diff. Preserve public APIs, compatibility and behavior unless an independently established defect requires change.

## 8. Data integrity, databases and concurrency

Inspect schema correctness, types, constraints, referential integrity, database-specific behavior, ORM mappings, query plans, indexes, connection pooling, transaction boundaries, isolation, atomicity, rollback, concurrent updates, lost updates, duplicate processing, retries, deadlocks, lock ordering, optimistic/pessimistic concurrency, cache consistency, orphaned records, schema migration safety, partial persistence, background jobs, cross-service consistency, idempotency and backup/restore.

Check data lifecycle, import/export fidelity, precision and relevant reporting calculations. Verify migrations against representative data in an isolated database; examine upgrade, downgrade or forward-recovery strategies and compatibility. Use concurrency and failure-injection tests where practical. Treat silent corruption or data loss as critical. Do not execute destructive migrations, queries or restore tests against production.

## 9. Networking, protocols and distributed systems (when applicable)

Inspect DNS, connectivity, proxies, routing, TLS certificate/hostname validation, connection pooling, resource cleanup, HTTP headers/status semantics, request/response contracts, redirect and cache behavior, reverse proxy trust settings, timeouts, cancellation, retry budgets, backoff/jitter, circuit breakers, load balancing and session affinity.

Test intermittent connectivity, high latency, connection reset, timeout, partial response, slow consumers, service unavailability, rate limiting, retries, duplicate events, out-of-order events and reconnection. Verify delivery guarantees, queue acknowledgement semantics, dead-letter behavior, deduplication, distributed clocks and partial failures. Do not assume networks are reliable, responses are ordered, retries are harmless, clocks agree or a failed response means the remote action never executed. Check failure behavior at each integration boundary and data consistency after recovery.

## 10. Test engineering and independent verification

Evaluate existing tests for missing coverage, brittle mocks, meaningless assertions and implementation-mirroring tests. Use appropriate unit, integration, end-to-end, API contract, regression, property-based, boundary-value, state-transition, concurrency, fuzz, mutation, formal verification, performance, security and failure-injection methods. Test real requirements and invariants rather than simply reproducing current implementation. Avoid mocking the very behavior under test.

For every confirmed defect: explain incorrect behavior; provide a minimal reproduction; add a failing regression test where practical; implement the smallest robust root-cause correction; show the test now passes; run relevant existing tests; check related code for equivalent defects. If an automated regression is impractical, record why and provide alternative repeatable evidence. Never weaken assertions, suppress failures or disable checks just to achieve passing results. Report skipped, failed, flaky and unavailable tests explicitly.

## 11. Reliability, operations and maintainability

Review startup/shutdown, configuration validation, environment differences, graceful degradation, timeouts, retries, cancellation, cleanup, resource disposal, logs, diagnostics, observability, metrics, traces, alerting, health checks, deployment consistency, upgrade/rollback, compatibility, dependency management, build reproducibility, recovery and operational documentation. Identify behavior that works locally but fails in deployment. Examine infrastructure, OS, container, reverse proxy, cloud and release configuration where applicable. Validate backup/recovery procedures in safe environments. Document external operational assumptions that cannot be established from the repository.

## 12. Specification-driven verification (including GitHub Spec Kit)

If the repository uses GitHub Spec Kit or another specification-driven methodology, discover and inspect the project constitution, feature specifications, implementation plans, task definitions, research, data models, API contracts, acceptance scenarios, checklists, architectural decisions and any other applicable artifacts. Do not assume a particular directory structure; discover the actual repository conventions.

Construct bidirectional traceability: Requirement → Implementation → Test → Verification evidence, and Implementation → Requirement or justified architectural necessity. Identify tasks marked complete without evidence, incomplete requirements, implementation/specification contradictions, missing acceptance tests, undocumented behavior, unjustified scope expansion, constitution violations, ignored architectural decisions, unverifiable requirements and contradictory or outdated specifications.

Do not blindly trust specifications or silently edit them to legitimize faulty implementations. Record ambiguous requirements and seek clarification when materially different business behaviors are plausible; continue independent work that is not blocked. Do not introduce speculative business rules. Keep specification corrections distinguishable from implementation corrections and obtain authorization for material scope or contract changes.

## 13. Adversarial cross-review

After specialist audits, assign high-risk modules and critical findings to independent reviewers who did not originally approve them. After repair, ask a reviewer who did not author the fix to attempt to falsify it. Investigate incorrect assumptions, overlooked edge cases, alternative inputs, concurrency, authorization bypasses, regression risks, misleading tests, hidden defects masked by defensive checks, simpler safer implementations, and requirements absent from tests. Review dismissed findings as well as accepted ones. Independently reproduce material defects and validate corrections wherever possible. Agent agreement is not proof; require concrete evidence.

## 14. Execution strategy

### Phase A — Discovery and baseline

1. Record Git revision, dirty working tree, environment and available tools; establish safe isolated execution.
2. Inventory the repository, identify all implemented features, map architecture, dependencies, trust boundaries, requirements and critical workflows.
3. Establish baseline build, lint, type checking, tests, static analysis and relevant security/performance results. Distinguish pre-existing failures from new failures.
4. Create the coverage ledger, risk map, applicability matrix and audit checkpoint. Select specialists, define scope and verification methods.

### Phase B — Independent specialist audits

Launch selected independent agents in parallel where supported. Partition work into tracked batches, read every applicable first-party source file in full, follow dependencies, verify workflows, gather evidence, and record limitations. Keep initial audits read-only with respect to implementation. Update the specialist selection as new risks emerge.

### Phase C — Consolidation and prioritization

Merge and deduplicate findings without losing related locations. Investigate disputed findings, verify severity, reproduce defects, identify root causes, dependencies and regression risks, and create a coordinated remediation plan. Distinguish confirmed defects, suspected defects, risks and optional improvements.

### Phase D — Repair and unslopping

Prioritize data corruption/loss, exploitable security vulnerabilities, critical functionality, incorrect business logic, reliability/concurrency, demonstrated performance defects, UI/UX/accessibility, architecture and maintainability, then code smells. Adjust priority when actual severity or dependencies warrant it. Make small, reviewable changes, address root causes, add regression tests and preserve intended behavior, public contracts and compatibility. Do not silently remove functionality, introduce unnecessary dependencies, or perform destructive production operations. Avoid concurrent overlapping edits. Escalate ambiguous requirements and high-impact architectural changes rather than guessing.

### Phase E — Independent fix verification

Assign significant corrections to reviewers other than their authors. Review changed code and affected dependencies, rerun reproductions and regression tests, challenge the fixes with alternative scenarios, verify integration behavior, and check for new security, performance, data integrity and maintainability problems.

### Phase F — Final comprehensive verification

Run all applicable checks again: clean build, compiler/type checking, lint, static analysis, unit/integration/end-to-end tests, contract tests, dependency and security audits, performance regression checks, UI/UX and accessibility verification, and applicable database/network/recovery tests. Record exact commands, environment and actual results. Re-examine final changed code and affected dependencies; invalidate stale evidence. Repeat discovery, repair and verification for newly identified actionable defects until completion gates are satisfied or remaining blockers are explicitly documented. Do not manufacture success by suppressing errors or weakening tests.

### Phase G — Independent acceptance review

Instantiate a Final Acceptance Auditor who is not the primary author of the fixes. This auditor must independently review original requirements, original implementation where needed, complete final diff, unresolved and dismissed findings, specialist applicability decisions, coverage ledger and verification evidence. Challenge critical workflows, regression risks, test effectiveness, missing coverage and release suitability. Perform independent verification where practical.

Return one of the following verdicts:

- **ACCEPTED:** All defined acceptance gates are satisfied with evidence.
- **CONDITIONALLY ACCEPTED:** Explicitly documented residual risks or limitations remain and require authorized acceptance; do not imply that unmet mandatory gates are satisfied.
- **REJECTED:** Significant unresolved defects, unmet mandatory gates or insufficient verification prevent acceptance.

Acceptance is not a guarantee of zero defects. Do not represent an AI-generated verdict as actual human release authorization.

## 15. Persistent audit state and context-window management

Assume the repository and verification workload may exceed any individual agent's context window. Never sacrifice review coverage to fit within a single session. Maintain `docs/audit/audit-state.md` as a persistent checkpoint containing current phase, starting and current revisions, source inventory or ledger references, completed and pending file reviews, specialist assignments, findings, investigations, repairs, executed tests and results, remaining verification requirements and next concrete actions. Update after every significant operation. Use repository artifacts as persistent memory rather than relying solely on conversation history.

Track separate dimensions of file status: reading (not reviewed, partially reviewed, fully read); static review (pending/completed); behavioral verification (pending/tested/limited); remediation (not needed/pending/fixed); independent re-verification (pending/completed); and scope/blocker status (included/blocked/excluded with justification). A fully read file is not necessarily behaviorally verified. Record revisions or file hashes; when code changes, invalidate relevant review and verification claims, including affected dependencies, and schedule re-review.

If a context compaction, termination, session interruption or execution limit occurs, persist checkpoints and resume when execution becomes available. Never silently skip remaining work or claim work will continue without an available execution mechanism. If unable to finish, report incomplete scope and next steps accurately.

Track independently: first-party inventory coverage, full-source reading coverage, static review coverage, feature verification coverage, requirements coverage, statement/branch test coverage, critical workflow coverage, security risk coverage, and regression verification coverage. Include denominators, methodology, evidence and justified exclusions. Do not conflate these measurements or substitute one for another.

## 16. Mandatory audit artifacts and reporting

Maintain the following artifacts under `docs/audit/` (adapt the location only if justified by repository conventions). Keep reports synchronized with the actual code revision. Avoid copying secrets, sensitive data or unnecessary source contents into reports.

| Artifact | Required contents |
|---|---|
| `audit-state.md` | Persistent checkpoint, phase, revisions, progress, remaining work and next actions |
| `audit-coverage.md` | Complete first-party source inventory, file/revision references, full-read status, static review, responsible specialists, feature mappings, verification methods and exclusions |
| `specialist-applicability.md` | Candidate disciplines, applicability classifications, justifications, selected roles, risk, priority and scope |
| `architecture-risk-map.md` | Architectural components, dependencies, data flows, trust boundaries, integrations, critical workflows and risks |
| `specialist-reports/` | Independent specialist reports, with source references, findings, evidence and limitations |
| `cross-disciplinary-findings.md` | Issues involving multiple components/disciplines, ownership, evidence and resolution |
| `verification-matrix.md` | Bidirectional requirement/feature/implementation/test/evidence mapping, specialist coverage, risks and final status |
| `audit-findings.md` | Unique IDs, categories, severity, confidence, affected feature, files/lines, description, root cause, reproduction/evidence, impact, proposed correction, status and final resolution |
| `audit-fixes.md` | Implemented corrections, rationale, changed files, associated finding IDs, regression tests, independent reviewer and verification results |
| `audit-test-results.md` | Commands, environment, revision, tests added, passed/failed/skipped, baseline and final build results, coverage, security/performance evidence and limitations |
| `audit-final-report.md` | Executive summary, source and feature coverage, findings by severity, repairs, unresolved risks, results by discipline, residual uncertainty, gate results, independent acceptance verdict and next steps |

For each finding distinguish confirmed defect, suspected defect, risk and optional improvement. Use Critical / High / Medium / Low severity based on actual impact and likelihood; do not inflate or downgrade severity to manipulate acceptance. Include reproducible evidence or clearly state that reproduction was not possible. Link reports by stable finding and requirement IDs.

Use verification states **Verified**, **Tested with limitations**, **Not verified**, **Blocked**, and **Not applicable (justified)**. Never mark an item verified without evidence. Record unavailable tools, credentials, external systems, infrastructure, runtime environments, ambiguous requirements and other blockers explicitly. Provide a concise final user-facing summary and links/paths to the detailed artifacts.

## 17. Strict rules

- No superficial reviews, blind trust, fabricated findings, fabricated test runs or fake completeness.
- No unsupported assertions that the software is bug-free or secure.
- No arbitrary exclusion of files, features or applicable disciplines; justify exclusions.
- No unnecessary rewrites, cosmetic-only unslopping, speculative optimizations or unnecessary dependencies.
- No symptom suppression in place of root-cause correction.
- No silent specification changes, feature removals or unjustified breaking changes.
- No destructive production operations, automatic deployments or exposure of secrets.
- No disabled checks, weakened assertions, hidden test failures or misleading coverage measurements.
- No unreviewed significant fixes or simulated independence presented as actual multi-agent review.
- No premature completion while mandatory audit scope remains unexamined or undocumented.
- No uncontrolled scope expansion: focus on correctness and hardening of implemented functionality, not speculative features.
- No unauthorized merge, push, deployment or other externally visible change. Preserve user work and report any actions that require authorization.

## 18. Completion and release acceptance gates

The following are targets, not assertions of achieved correctness. Report actual measurements and supporting evidence for each. A blocked or unmet gate is not a passing gate. Do not declare the audit accepted until mandatory gates are satisfied; explicitly identify exceptions requiring authorized acceptance.

| Gate | Target |
|---|---|
| First-party source inventory | 100% accounted for |
| Applicable first-party source review | 100% fully read and reviewed |
| Specialist applicability | 100% assessed and documented |
| Implemented features mapped | 100% |
| Requirements traceability | 100% accounted for where requirements exist; gaps documented |
| Critical workflow verification | 100% verified |
| Security-critical workflow verification | 100% verified |
| Unresolved confirmed Critical defects | 0 |
| Unresolved confirmed High defects | 0 |
| Unresolved actionable Medium defects | 0 unless explicitly accepted by an authorized decision-maker |
| Low-severity defects | Resolve where practical; document and prioritize remainder |
| Unexplained test failures | 0 |
| Regression verification of significant fixes | 100% |
| Unjustified review exclusions | 0 |
| Applicable automated checks | Executed and results recorded; blocked checks explicitly identified |
| Independent final acceptance review | Required |
| Residual risks and limitations | Documented accurately |

Do not confuse complete inventory, full-source reading, high test coverage or specialist consensus with proof of correctness. Aim to resolve all actionable defects while preserving intended behavior and avoiding unnecessary risk. If any mandatory gate cannot be met, report the audit as incomplete, conditionally accepted only where explicitly appropriate, or rejected; provide concrete outstanding work and do not imply readiness for release.

## 19. Start now

Begin with repository discovery, safe execution setup, baseline verification and complete feature/source inventory. Select the appropriate multidisciplinary specialist team based on actual architecture and risks. Perform independent audits, consolidate evidence, repair validated defects, unslop code responsibly, add regression tests, and execute independent verification and final acceptance. Continue as far as available tools, permissions and execution limits safely allow. Do not stop at a generic review or recommendations. Deliver the actual changes, evidence, coverage ledger, and honest final verdict.
