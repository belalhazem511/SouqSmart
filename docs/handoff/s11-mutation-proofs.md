# S11 — single table of mutation proofs (all protections)

Every row is one protection disabled on purpose, the named test that then FAILS, and the restore
that makes it pass again. Method: copy the file (or replace the exact string), build, run the
named test with `--filter FullyQualifiedName~<test>`, observe `Failed!`, restore the file, rebuild
(0 warnings / 0 errors). No mutation is committed; `git status` is clean after each proof.

Parts: M1–M12 were recorded in `phase-6-s11-hardening2-progress.md`, M13 and M14–M25 in
`phase-6-s11-hardening3-progress.md`. Part 3 ran M14–M25 with a script that replaces one exact
string, builds, runs the test, restores the file from memory, and rebuilds the clean tree
(`0 Warning(s) 0 Error(s)` at the end). Every mutant was KILLED (the named test failed).

| # | Part | Protection | Exact way it was disabled | Named test that fails | Result |
|---|---|---|---|---|---|
| M1 | 2 | Return quantity cap (row lock + aggregate sum) | Dropped the `alreadyReturned + qty > item.Quantity` guard in `CreateReturnHandler` (`AfterSalesFeature.cs`) | `Proof1_parallel_returns_never_exceed_the_ordered_quantity` | KILLED |
| M2 | 2 | Return window | Disabled the `now > deliveredAt + window` comparison in `CreateReturnHandler` | `Return_is_refused_when_the_configured_window_has_closed` | KILLED |
| M3 | 2 | POLICY_TBD gate on accepting inspection | Removed the `request.Accepted == true` → `PolicyTbd` throw in `InspectReturnHandler` | `Return_routes_enforce_roles_ownership_and_response_equals_database` | KILLED |
| M4 | 2 | Conditional return transition (`affected == 1`) | Changed `TransitionReturnAsync` to return `true` instead of `rows == 1` in `AfterSalesStore` | `Return_transition_has_one_winner_under_parallel_conditional_updates` | KILLED |
| M5 | 2 | Internal-note filter in the message list | Removed the staff-only internal filter in the message list query | `Support_tickets_and_conversations_enforce_access_visibility_idempotency_and_read_counters` | KILLED |
| M6 | 2 | Control-character rejection in messages | Disabled the control-character rule in `Message.NormalizeBody` | same | KILLED |
| M7 | 2 | Author-only review edit | Removed the `review.CustomerUserId != caller.UserId` check in `UpdateReviewHandler` | `Reviews_enforce_purchase_eligibility_uniqueness_author_only_and_aggregates` | KILLED |
| M8 | 2 | Product aggregate recompute after review create | Removed `RecomputeProductRatingAsync` from `CreateReviewHandler` | same | KILLED |
| M9 | 2 | Read route clears the caller's own counter only | Swapped the staff/customer side in `MarkRead` | `Support_tickets_and_conversations_...` | KILLED |
| M10 | 2 | Message idempotency key scoped to sender | Dropped the sender scope from the client-key lookup | same | KILLED |
| M11 | 2 | Bidi control rejection in messages | Disabled the bidi-control rule in `Message.NormalizeBody` | same | KILLED |
| M12 | 2 | HTML tag rejection in messages | Disabled the HTML-tag rule in `Message.NormalizeBody` | same | KILLED |
| M13 | 3 | Public review list Published-only filter | Removed `r.Status == ReviewStatus.Published &&` from the product review query in `AfterSalesStore.cs` | `Product_review_list_is_cursor_paged_with_summary_recomputed_from_published_rows` | KILLED |
| M14 | 3 | Ship transition atomicity: Approved→AwaitingShipment and AwaitingShipment→InTransit in one transaction | Inserted an early `await transaction.CommitAsync(cancellationToken);` right after `BeginTransactionAsync` in `ShipReturnHandler` (`AfterSalesFeature.cs`), so the first move commits on its own | `Ship_return_is_atomic_when_the_second_move_fails` | KILLED (row left `AwaitingShipment`) |
| M15 | 3 | Delivered-only return eligibility | Changed `if (order.Status is not (OrderStatus.Delivered or OrderStatus.Completed))` to `if (false && order.Status is not (...))` in `CreateReturnHandler` | `Return_routes_enforce_roles_ownership_and_response_equals_database` | KILLED |
| M16 | 3 | One review per order item (pre-check before the insert) | Changed `if (await store.FindReviewByOrderItemAsync(item.Id, ...) is not null)` to `if (false && await ...)` in `CreateReviewHandler` | `Reviews_enforce_purchase_eligibility_uniqueness_author_only_and_aggregates` | KILLED (DB unique index then broke the insert) |
| M17 | 3 | Review refused for a refunded or fully returned item | Changed `if (returned >= item.Quantity \|\| item.Status == OrderItemStatus.Refunded)` to `if (false && (...))` in `CreateReviewHandler` | `Review_is_refused_for_a_fully_returned_item` (new in part 3) | KILLED |
| M18 | 3 | Review verified-purchaser check (item belongs to the caller's order) | Changed `if (order is null \|\| order.CustomerUserId != caller.UserId)` to `if (order is null)` in `CreateReviewHandler` | `Reviews_enforce_purchase_eligibility_uniqueness_author_only_and_aggregates` | KILLED (foreign customer got 201 instead of 404) |
| M19 | 3 | Duplicate-message window (2 s) | Changed `if (settings.DuplicateMessageWindowSeconds >= 0 && await store.HasRecentDuplicateMessageAsync(...))` to `if (false && ...)` in `SendMessageHandler` | `Message_idempotency_key_returns_the_same_message_and_internal_notes_stay_hidden` | KILLED |
| M20 | 3 | Request-hash conflict: same key, different body / internal flag | Changed `if (!string.Equals(existing.RequestHash, requestHash, StringComparison.Ordinal))` to `if (false && ...)` in `SendMessageHandler` | `Idempotency_key_is_scoped_to_sender_and_covers_body_and_internal_flag` | KILLED |
| M21 | 3 | Conversation unread-counter row lock on send | Replaced `store.LockConversationAsync(request.Id, ...)` with `store.FindConversationAsync(request.Id, ...)` in `SendMessageHandler` (`SupportFeature.cs`) | `Parallel_messages_keep_the_unread_counter_consistent` | KILLED (lost increments) |
| M22 | 3 | Participant-only conversation access (messages list / send / read) | Changed `if (c.CustomerUserId == caller.UserId \|\| c.CounterpartyUserId == caller.UserId)` to `if (c.CustomerUserId != Guid.Empty \|\| ...)` in `SupportRules.CanAccessAsync` | `Support_tickets_and_conversations_enforce_access_visibility_idempotency_and_read_counters` | KILLED |
| M23 | 3 | Participant-only ticket access (customer side) | Changed `if (!staffSide && ticket.CustomerUserId != caller.UserId)` to `if (!staffSide && ticket.CustomerUserId == Guid.Empty)` in `GetTicketHandler` | same | KILLED |
| M24 | 3 | Support ticket numbering uniqueness under parallel creation | Replaced `var sequence = await store.NextSequenceAsync("support_ticket_numbers", cancellationToken);` with `var sequence = 7L;` in `CreateTicketHandler` | `Parallel_ticket_creation_assigns_unique_sequential_numbers` (new in part 3) | KILLED |
| M25 | 3 | RLS guard detects a table without row level security | Appended `AND c.relname <> 'rls_guard_probe'` to the `UncoveredTables` query in `S5/Database/RowLevelSecurityTests.cs` (guard blind to the probe table; the probe test already creates `public.rls_guard_probe` with RLS off) | `The_guard_reports_a_table_that_has_no_row_level_security` | KILLED |
| M26 | 3 | Review cursor tie-break (total order under equal sort keys) | Changed all three `r.Id.CompareTo(anchorId) < 0` clauses to `< -10` in `AfterSalesStore.ListReviewsAsync` (the id can never advance) | `CursorPaginationTests.Review_cursor_pages_identical_and_microsecond_close_keys_once_each_at_every_page_size` (3 of 4 cursor tests fail) | KILLED |
| M27 | 3 | Tracked read of the admin product write row | Put `AsNoTracking()` back on `db.Products` in `CatalogGovernanceStore.FindProductRowAsync` | `ProductApprovalPersistenceTests.A_product_row_mutated_through_the_governance_store_persists_publication` and `GovernancePersistenceTests.Admin_approval_publishes_the_product_in_postgresql_not_only_in_the_response` | KILLED (product stayed Draft) |
| M29 | 4 | COD `PendingPayment -> Processing` allowed only for COD | Changed `(PendingPayment, Processing) => cashOnDelivery` to `=> false` in `VendorOrder.CanTransitionTo` | `CodOrderTests.Cod_order_is_processed_shipped_and_delivered_then_captured_once_and_can_be_returned` | KILLED (FAIL on first run, restored PASS) |
| M30 | 4 | The read-back registry cannot silently accept a mutating route | Deleted the row `POST api/v1/auth/2fa/setup` from `PersistenceReadbackRegistry.cs` | `PersistenceReadbackMetaTests.Every_served_mutating_route_has_a_readback_entry_and_every_named_test_exists` | KILLED (FAIL on first run, restored PASS) |
| M28 | 3 | Tracked read of the vendor product write row | Put `AsNoTracking()` back on `db.Products` in `CatalogGovernanceStore.FindVendorProductAsync` | `GovernancePersistenceTests.A_vendor_edit_of_a_draft_product_is_stored_in_postgresql` | KILLED (edit stayed in the response only) |

Totals: **25 mutation proofs, 25 KILLED, 0 survived.** Every S11 protection listed in the part 2
"NOT mutation-proven" paragraph now has a killed row. The tests added in part 3 for the previously
untested protections are in `S11/Database/AfterSalesConcurrencyTests.cs`:
`Review_is_refused_for_a_fully_returned_item`, `Ship_return_is_atomic_when_the_second_move_fails`
(a `DispatchProxy` over `IAfterSalesStore` throws on the second ship move; the row must stay
`Approved`), and `Parallel_ticket_creation_assigns_unique_sequential_numbers`.

Not covered by a mutation row: HTTP rate limits (429), CSRF, session revalidation — these belong to
the S1–S10 slices and were proven there; the S11 HTTP tests prove the 429 buckets end to end.
