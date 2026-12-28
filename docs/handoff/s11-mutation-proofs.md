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

| M31 | 5 | The frozen gap baseline refuses a gap that is not in the frozen file | Set the registry row `PATCH api/v1/reviews/{id:guid}` back to an empty test name (gap) without adding the key to `PersistenceReadbackFrozenGaps.cs` | `PersistenceReadbackMetaTests.Every_served_mutating_route_has_a_readback_entry_and_every_named_test_exists` | KILLED (FAIL, restored PASS) |
| M32 | 5 | The CI Category=Database exact-count gate drops a test that loses the trait | Removed `[Trait("Category","Database")]` from `CodOrderTests` | `DatabaseTestInventoryTests` (counted 172 vs baseline 176) and the Category=Database run (172) | KILLED (FAIL, restored PASS) |
| M33 | 5 | `PATCH /vendor/orders/{id}/status` unknown status is 400, never 500 | Put `Enum.Parse` back in `UpdateVendorOrderStatusHandler` | `CodOrderTests.Cod_order_cancel_is_refused_after_processing_and_there_is_no_delivery_failure_transition` | KILLED (found 500, restored PASS) |
| M34 | 5 | Verify-email consumes the one-time token | Removed `token.Consume` in `VerifyEmailHandler` | `AuthPersistenceTests.Verify_email_marks_the_account_consumes_the_token_and_creates_a_session` | KILLED (found Pending, restored PASS) |
| M35 | 5 | Logout revokes the caller session | Removed `session.Revoke` in `LogoutHandler` | `AuthPersistenceTests.Logout_revokes_the_caller_session_or_every_session_with_all_devices` | KILLED (RevokedAt found null, restored PASS) |
| M36 | 5 | Retry payment validates the method (unknown method is 400, never 500) | Reverted `Finance/Payments.cs` to the pre-fix state (`git checkout` of the file: `Enum.Parse` and no validator rule) | `MoneyPersistenceTests.Payment_retry_creates_one_new_attempt_and_refuses_a_pending_one` | KILLED (found 500, restored PASS) |
| M37 | 5 | Webhook refuses an amount that does not match the payment | Removed the `payload.Amount != payment.Amount` guard in `Finance/Webhooks.cs` | `MoneyPersistenceTests.Payment_webhook_rejects_tampered_stale_or_unknown_requests_and_writes_nothing` | KILLED (mismatch answered 200, restored PASS) |
| M38 | 5 | Cart coupon application stores the coupon on the cart | Removed `cart.ApplyCoupon(coupon.Id, clock.GetUtcNow())` in `Shopping/Cart.cs` | `MoneyPersistenceTests.Cart_coupon_is_applied_replaced_refused_and_removed_in_postgresql` | KILLED (FAIL, restored PASS) |

| M39 | 5 | TOTP replay guard consumes the step of the MATCHED code (a code used before a 30-second boundary stays refused after it) | In `VerifyTwoFactorHandler` (`Authentication/VerifyTwoFactor.cs`) replaced `out var step` with `out _` and `TryConsumeTwoFactorStep(step, now)` with `TryConsumeTwoFactorStep(now.ToUnixTimeSeconds() / 30, now)` (the pre-fix clock step; the soak run 32 failure) | `AuthPersistenceTests.Two_factor_code_used_in_its_step_stays_refused_after_the_step_boundary` | KILLED (replay answered 200, restored PASS) |

| M40 | 6 | TOTP verify guard is one conditional UPDATE (the step must be greater than the stored step) | In `VerifyTwoFactorHandler` replaced `await store.TryConsumeTwoFactorStepAsync(user.Id, step, now, cancellationToken)` with `user.TryConsumeTwoFactorStep(step, now)` → `Twenty_concurrent_verifications_of_one_code_mint_exactly_one_session` FAIL (more than one 200), restored PASS |
| M41 | 6 | TOTP enrolment confirmation guard is one conditional UPDATE | Same revert in `EnableTwoFactorHandler` → `Twenty_concurrent_enrolment_confirmations_enable_two_factor_once_and_issue_one_recovery_set` FAIL, restored PASS |
| M42 | 6 | The conditional UPDATE compares the step (`two_factor_last_used_step IS NULL OR < `) | In `IdentityStore.TryConsumeTwoFactorStepAsync` dropped the step condition (`WHERE id = ` only) → all 4 `TwoFactorAtomicityTests` FAIL, restored PASS |
| M43 | 6 | Email verification token is consumed by one conditional UPDATE (`status = Pending AND expires_at > now`) | In `VerifyEmailHandler` replaced `store.TryConsumeVerificationTokenAsync(token.Id, now, ...)` with `token.Consume(now)` → `Twenty_concurrent_email_verifications_create_one_session_and_consume_the_token_once` FAIL (20 of 20 OK), restored PASS |
| M44 | 6 | Password reset token is consumed by one conditional UPDATE | Same revert in `ResetPasswordHandler` → `Twenty_concurrent_password_resets_change_the_password_once_and_consume_the_token_once` FAIL (20 of 20 NoContent), restored PASS |
| M45 | 6 | Badge visibility uses the injected `IClock` | `CompanyStore.ListBadgesAsync` filter back to `DateTimeOffset.UtcNow` → `Company_badge_visibility_uses_the_injected_clock_at_the_exact_boundary` FAIL ("collection is empty"), restored PASS |
| M46 | 6 | Failed code attempts only count on a Pending token (one conditional UPDATE; a consumed token is never overwritten) | In `VerifyEmailHandler` replaced `store.RegisterFailedTokenAttemptAsync(token.Id, now, ...)` with `token.RegisterFailedAttempt(now)` + `store.SaveChangesAsync` → `Failed_attempt_never_overwrites_a_consumed_verification_token` FAIL (`Invalidated`), restored PASS |

Totals: **41 mutation proofs, 41 KILLED, 0 survived.** Every S11 protection listed in the part 2
"NOT mutation-proven" paragraph now has a killed row. The tests added in part 3 for the previously
untested protections are in `S11/Database/AfterSalesConcurrencyTests.cs`:
`Review_is_refused_for_a_fully_returned_item`, `Ship_return_is_atomic_when_the_second_move_fails`
(a `DispatchProxy` over `IAfterSalesStore` throws on the second ship move; the row must stay
`Approved`), and `Parallel_ticket_creation_assigns_unique_sequential_numbers`.

Not covered by a mutation row: HTTP rate limits (429), CSRF, session revalidation — these belong to
the S1–S10 slices and were proven there; the S11 HTTP tests prove the 429 buckets end to end.
