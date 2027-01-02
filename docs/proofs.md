# What proves each guarantee

Every guarantee of the platform is held by something that fails when it breaks: a test, an analyzer or a check.
`ProofTests` fails the build when a name in the right column no longer exists, so a renamed or deleted proof cannot
go unnoticed.

A name is a test class, one test of it, a diagnostic id or a file.

## Structure and module boundaries

| Guarantee | Proof |
| --- | --- |
| Project references follow the matrix | `FRAPPE0002`, `FRAPPE0003`, `FRAPPE0004`, `ModuleShapeTests.EveryModuleLayer_ReferencesOnlyWhatTheMatrixAllows`, `BuildingBlockReferenceTests` |
| Domain, Application and Contracts use no package | `ModuleShapeTests.DomainApplicationAndContracts_ReferenceNoPackageAndNoSharedFramework` |
| Only Contracts and the module class are public | `ModuleShapeTests.OnlyContractsAndTheModuleClass_ArePublic` |
| Contracts hold only facades, records, events and commands, and no domain type | `ModuleShapeTests.Contracts_HoldOnlyFacadesRecordsEventsAndCommands`, `ModuleShapeTests.Contracts_AreMadeOfPrimitivesAndOtherContracts` |
| Every module is in the list the hosts load | `ModuleShapeTests.EveryModuleOnDisk_IsInTheListTheHostsLoad` |
| Host code names no module | `HostTests.HostCode_NeverReferencesAModule` |
| No project is called Common, Shared, Utils or BuildingBlocks | `FRAPPE0001` |
| A host that is given an argument it does not know starts nothing, and says what it takes | `HostArgumentTests`, `HostTests.EveryHost_AnswersWhatItIsStartedWith` |
| Each host starts only its own work | `HostRoleTests.Api_IsReady_AndStartsNoMessagingWork`, `HostRoleTests.Worker_IsReady_RunsTheMessagingWork_AndMapsNoEndpoint`, `HostRoleTests.Jobs_IsReady_RunsOnlyTheClock_AndMapsNoEndpoint` |

## Commands, queries and the trigger pipeline

| Guarantee | Proof |
| --- | --- |
| The pipeline has one order, and only the five triggers run it | `TriggerPipelineTests`, `UnitOfWorkTests.TriggerWithEveryOptionalStep_RunsExactlyTheDeclaredOrder`, `HandlerTests.OnlyTheTriggers_RunThePipeline` |
| A run is one operation whatever its attempts, and knows who started the chain it belongs to, through every message | `OperationTests`, `OutboxComposerTests.EveryEvent_SaysWhoStartedTheWork_AlsoAGlobalOne`, `CalibrationTests.RequestedOverHttp_IsAccepted_AndTheWidgetShowsTheOutcome` |
| A session says who acts, by the name they have now, which no log and no message ever shows | `SessionActorTests`, `ActorTests` |
| A name that cannot be decrypted keeps nobody out | `SessionActorTests.NameThatCannotBeRead_KeepsNobodyOut` |
| No operator command runs without the name of whoever runs it | `GiveAccountBackTests.Command_ThatDoesNotSayWhoRunsIt_DoesNothing`, `OperatorCommandHostTests` |
| No mediator | `ForbiddenPackageTests.ForbiddenPackage_IsInNoLockFileOfWhatShips` |
| One handler per command and query, and no decorators | `HandlerTests.EveryCommandAndQuery_HasExactlyOneHandler`, `HandlerTests.NoHandler_DecoratesAnother` |
| Consecutive reads outside a command see only the caller's tenant | `PoolerTests.ConsecutiveReads_WithNoCommandAround_SeeOnlyTheCallersTenant` |
| Only the unit of work saves, and only the Migrator migrates and saves the data a module ships | `eng/BannedSymbols.txt` |
| Error codes follow the grammar and are unique | `FRAPPE1002`, `FRAPPE1003`, `HandlerTests.EveryErrorCode_IsDeclaredInOnePlace` |
| No `Result` is discarded | `FRAPPE1005` |
| Handlers return expected failures instead of throwing | `FRAPPE1016` |
| Commit on success, roll back on failure | `UnitOfWorkTests.SuccessfulCommand_RunsTheStepsInTheDeclaredOrderAndCommitsOnce`, `UnitOfWorkTests.FailedCommand_RollsBackAndCommitsNothing` |
| A caller who leaves before the answer is no fault, burns no objective and hides no failure of the rest | `UnitOfWorkTests.CallerThatLeaves_IsNoFaultOfOurs_AndAnythingElseThatIsCancelledIs`, `AlertRuleTests` |
| An already handled failure still records its inbox row | `MessageTriggerTests.FailureDeclaredAsAlreadyHandled_RollsBackButRecordsTheInboxRowSeparately` |
| A retry runs in a fresh scope | `UnitOfWorkTests.RetriedAttempt_GetsAFreshScopeAndLeavesNothingBehind` |
| Inner calls join the open unit of work | `UnitOfWorkTests.HandlerCallingOtherHandlers_JoinsOneUnitOfWork` |

## Persistence and tenant isolation

| Guarantee | Proof |
| --- | --- |
| A tenant never reads another's rows, with filters off or raw SQL | `TenantIsolationTests.IgnoreQueryFilters_AsAnotherTenant_StillReturnsNoRows`, `TenantIsolationTests.RawSql_AsAnotherTenant_ReturnsNoRowsFromRootOrChildTables`, `TenantIsolationTests.EveryTableWithRowsOfATenant_IsEmptyForAnotherTenantAndForNone` |
| Two tenants share a server connection behind PgBouncer | `PoolerTests.TwoTenants_InterleavedOnOneServerConnection_OnlyEverSeeTheirOwnRows`, `PoolerTests.ServerConnection_KeepsNothingOfTheTenantThatUsedIt` |
| A crowd at one host waits for a connection and leaves the others theirs | `ConnectionBudgetTests` |
| A request or a message never holds one connection while it waits for another | `PoolerTests.RequestWithAnIdempotencyKey_NeverHoldsOneConnectionWhileItWaitsForAnother`, `PoolerTests.HandlerThatReadsAFeatureFlag_UsesOnlyTheConnectionItHas`, `UnitOfWorkTests.CommandWithAnIdempotencyKey_ReservesItBetweenTheChecksAndTheWork`, `LanguageUnderLoadTests` |
| Unique indexes of a tenant's table start with the tenant | `PersistenceModelTests.EveryUniqueIndex_StartsWithTheTenantColumn` |
| The runtime role cannot bypass row-level security | `TenantIsolationTests.RuntimeRole_IsNeitherSuperuserNorOwnerAndCannotBypassRowLevelSecurity`, `MigratorTests.RuntimeRoleThatBypassesRowLevelSecurity_IsRefused` |
| Every table has a tenant column and a policy, unless it is declared global and reviewed | `PersistenceModelTests.EveryTable_CarriesTheTenantColumn`, `PersistenceModelTests.EveryGlobalTable_IsInTheReviewedList`, `MigratorTests.TableWithoutATenantPolicy_FailsThePolicyCoverageCheck` |
| A policy changed by hand, or one more that lets rows through, stops the Migrator | `MigratorTests.PolicyThatLetsAnotherTenantIn_FailsThePolicyCoverageCheck` |
| Each transaction that changes something leaves one entry with it, or neither is committed, and those of one run share its operation | `AuditCaptureTests.ChangeAndItsEntry_AreCommittedTogether_OrNeitherIs`, `AuditCaptureTests.EachUnitOfWorkThatCommits_LeavesOneEntry_OfTheSameOperation`, `AuditCaptureTests.WorkThatFails_OrThatChangesNothing_LeavesNoEntry` |
| An entry says who, what and each field before and after, also of a part, of what is created and of what is deleted | `AuditCaptureTests`, `AuditReaderTests` |
| A part of an aggregate is told apart by the whole way to it, and one whose key may not be shown stops the model | `AuditReaderTests`, `AuditFieldsTests.KeyOfAPart_ThatMayNotBeShown_StopsTheModel` |
| Everything the application writes is audited, or says why it is not | `AuditListTests.WhatIsLeftOut_AlwaysSaysWhy` |
| Rows changed without loading them are in the audit, each by whoever really changed it, and nothing EF Core offers for it compiles without a reason | `AuditCaptureTests.ManyRowsAtOnce_AreNamed_AndOnlyTheOnesThatWereThere`, `AuditCaptureTests.RowsChangedAtOnce_MoveTheirVersion_AndSayWhoAndWhen`, `eng/BannedSymbols.txt`, `AuditCaptureTests.RowsThatHadTheValueAlready_AreNeitherNamedNorCounted` |
| What people do with their account is in the audit, with no secret and nothing personal | `AuditTests` |
| An action keeps its name, no two operations share one, and which of them are delicate reads or sessions is a reviewed list | `ContractSnapshotTests.ActionsOfTheAudit_MatchTheCommittedSnapshot_AndAreEachOfOneOperation` |
| Whoever is refused leaves who, what and from where, and is refused also when that cannot be written | `AuditAccessTests.Refusal_SaysWhoWantedWhat_InTheTenantTheyWantedItIn`, `AuditAccessTests.RefusalThatCannotBeWritten_IsStillOne_AndIsCountedAsLost`, `AuditNoticeTests` |
| Who belongs to a tenant is read once for each request and never kept, so an access that ends, ends with the next one | `MembershipTests` |
| Whoever names a tenant they are no member of is told to nobody of that tenant | `AuditAccessTests.Stranger_IsToldToWhoeverRunsThePlatform_AndNotToTheTenantTheyNamed` |
| A delicate read says what it showed, or why it cannot | `FRAPPE1020` |
| A delicate read is answered only once the audit says who asked | `PhotoTests.PhotoThatIsSeen_SaysWhoSawIt_BeforeItIsGiven`, `PhotoTests.PhotoNobodyCouldSayWhoSaw_IsNotGiven` |
| An entry keeps the address and the device encrypted, each with a proof that outlives it | `AuditAccessTests.Change_SaysWhereItWasDoneFrom_AndWhatFollowsFromItDoesNot`, `AuditAccessTests.Origin_IsEncrypted_AndHasAProofThatOutlivesIt` |
| Somebody who comes in signs the entry, and a failure says the account when there is one and never the address they typed | `AuditTests.WhoeverComesIn_IsThemselves_AndWhatTheyDidThereIsKeptAYear`, `AuditTests.FailureToComeIn_SaysTheAccountWhenThereIsOne_AndNeverTheAddressTheyTyped`, `AuditTests.ProofThatFails_IsOfWhoeverHoldsTheSession`, `AuditTests.WrongCodeOfAReset_IsAFailureToComeIn_AndTheRightOneIsAChangeOfThePassword`, `GiveAccountBackTests.TryOnAnAccountWithNoPassword_SaysWhichAccountItIs` |
| The same refusal many times is a few entries and one that says how many more, written once, and a count that is lost is told and known | `AuditRepetitionTests`, `AuditRepetitionsTests`, `SharedCounterTests` |
| The time of a failed sign-in, or of a wrong code of a reset, does not tell whether there is an account | `AuditRecorderTests.FailureToComeIn_TakesTheSame_WhateverIsDoneWithIt`, `PasswordResetTests.WhoseResetItIs_IsFoundWithoutReadingEveryAccount` |
| Whoever reads the audit of a tenant sees its entries and no other's, and never an address | `ListAuditEntriesTests.Tenant_ReadsNothingOfAnother`, `ListAuditEntriesTests.Change_SaysWhoDidWhatToWhat_WithEachFieldBeforeAndAfter_AndNeverTheAddress` |
| Reading the audit is no way around a permission: values need the one of the thing too, and what is hidden is said | `EntryPresenterTests.Values_NeedThePermissionOfTheAudit_AndTheOneOfTheThing`, `EntryPresenterTests.WhichPartItIs_IsToldToWhoeverSeesTheValues`, `ListAuditEntriesTests.Values_NeedBothPermissions_AndWithoutThemTheEntryIsThereAllTheSame`, `AuditListTests.WhatBelongsToATenant_SaysWhichPermissionShowsItsValues`, `EntryPresenterTests.Name_NeedsThePermissionOfTheThing_AndNoOther` |
| Sessions, delicate reads and refusals are shown only with their permission, and asking for them without it is a refusal | `ListAuditEntriesTests.Accesses_AreShownOnlyToWhoeverMaySeeThem_AndAskingForThemIsARefusal`, `GetAuditEntryTests.EntryTheCallerMayNotSee_IsAnsweredAsOneThatIsNotThere` |
| Reading the audit is in the audit, once for each list, and nobody makes up a page that leaves nothing | `ListAuditEntriesTests.Pages_GoFromTheNewest_WithNothingTwiceAndNothingMissing_AndAreOneReading`, `ListAuditEntriesTests.Cursor_IsGoodOnlyForItsList_ItsPersonAndItsTenant`, `AuditCursorTests` |
| A page of the audit goes on exactly from where the last one ended | `ListAuditEntriesTests.Pages_OfTheSameMoment_LoseNothing_AlsoWhenTheirLastEntryIsGone` |
| A tenant is told that whoever runs the platform did something in it, and neither who nor why | `EntryPresenterTests.WhoeverRunsThePlatform_IsItsSupport_AndSaysNoReason` |
| What the audit names has a text for people, in every language | `AuditListTests.WhateverTheAuditNames_HasATextForPeople`, `SystemTextTests.NoText_WaitsForItsTranslation` |
| Whoever runs the platform sees the audit of a tenant only by leaving it there, and that tenant is told, and neither who nor why | `InspectTrailTests.Tenant_IsTold_AndNeitherWhoNorWhy`, `InspectTrailTests.InspectionThatCannotBeWritten_ShowsNothing` |
| Nobody is erased from the audit without somebody saying first who asked and why | `EraseActorTests.Erasure_ThatStopsHalfWay_IsWrittenDownAllTheSame` |
| What a command shows is alone in the standard output, and names nobody in the logs | `OperatorCommandHostTests` |
| A command that is not understood shows nothing and does nothing | `InspectTrailTests.CommandThatMakesNoSense_ShowsNothing`, `EraseActorTests.CommandThatIsNotWhole_ErasesNobody` |
| What the audit has kept for long enough goes by itself, each kind in its time, and is told once whatever stops half way | `KeepPeriodsTests`, `KeepPeriodsHandlerTests.PeriodInUse_StaysWrittenDown_AndIsLateAfterADay`, `KeepPeriodsHandlerTests.PeriodThatIsNotOverAnyMore_Stays_AndIsNotLate`, `KeepPeriodsHandlerTests.PeriodThatWentBeforeTheSettingWasPutRight_IsSettledOnce` |
| Where something was done from never outlives its entry, or nobody could take it out of the audit | `RetentionOptionsTests.WhereItWasDoneFrom_IsNotKeptLongerThanItsEntry`, `KeepPeriodsHandlerTests.WhereItWasDoneFrom_GoesBeforeItsEntries` |
| There is room for the months to come, and somebody is told when there is not | `KeepPeriodsTests.ThereIsRoomForTheMonthsToCome`, `KeepPeriodsHandlerTests.NoRoomForNextMonth_IsTold` |
| A key that is rotated reaches the audit, and an erased person does not come back with it | `KeyRotationTests` |
| Whoever has the whole database cannot change an entry, add one of before or take one away without being found | `SealTests.EntryThatWasTouched_IsFound_AndSaysWhatItWas`, `SealTests.SealThatWasTouched_IsFound`, `SealHistoryTests.EntryOfADayItWasNotWrittenIn_IsTold` |
| Nobody has a change of theirs signed: not through the last seal, not with a copy they wrote, and not by starting again | `SealTests.SealThatWasTouched_IsNeverGoneOnFrom`, `SealHistoryTests.CopyNobodySigned_IsNoReasonToStartAgain`, `SealHistoryTests.EntryThatWasTouched_IsFound_AlsoAfterSomebodyStartedAgain`, `SealHistoryTests.HistoryThatWasWrittenAgain_IsToldForEver_AlsoWithEverySealTakenAway` |
| Every entry is in one seal, also one that commits late, and an hour in which nothing happened has its own | `SealTests.EntryThatCommitsLate_IsInTheNextSeal`, `SealTests.HourInWhichNothingHappened_IsSealedToo_AndCopiedOutside`, `RestoredDatabaseTests` |
| An erasure nobody ran, or of before, explains nothing that is missing | `SealTests.ErasureNobodyRan_ExplainsNothing`, `SealHistoryTests.ErasureOfBefore_ExplainsNothingOfWhatCameAfterIt` |
| A period is missed unless what ends it did, whatever a setting says or somebody wrote down | `SealHistoryTests.MonthThatIsOver_AndSomebodyElseTook_IsMissed` |
| Nobody says that a seal that is not there holds | `SealTests.SealThatIsNotYet_IsRefused_AndNotSaidToBeWhole` |
| A tenant that is erased leaves in the audit who did what by their ids, and breaks no seal | `EraseTenantTests`, `EraseTenantsTests` |
| A tenant that is erased leaves every table that carries it, twice, and a module that cannot be emptied stops no other and is told | `TenantErasureTests`, `TenantPartsTests` |
| Nobody has a tenant erased by writing in the database, nor by hand in the audit alone | `EraseTenantTests.ErasureThatNobodySigned_EmptiesNothing`, `EraseTenantTests.TenantErasedByHand_IsRefused`, `TenantErasureTests.ErasureThatNobodySigned_EmptiesNothing` |
| A person who is erased and a period that ended break no seal | `SealTests.PersonWhoIsErased_BreaksNoSeal`, `SealHistoryTests.PeriodThatEnded_BreaksNoSeal_AndOneThatSomebodyTookDoes`, `SealHistoryTests.MonthThatHadNoRoom_BreaksNoSeal_WhenHalfOfItIsOver` |
| A seal whose copy was not made is told, and copied by the next run | `SealTests.SealThatWasNotCopied_IsTold_AndCopiedByTheNextRun` |
| What did not hold is read again each day until it does | `SealHistoryTests.SealThatDidNotHold_IsReadAgainEachDay` |
| A sealing that is held back, and a verification that is not let to see, say so | `SealHistoryTests.TransactionThatStaysOpen_IsSeen_AndWhatWaitedForItIsNotTakenForForged`, `SealHistoryTests.VerificationThatIsNotLetToSee_SaysSo` |
| A database that went back is not sealed until somebody says why | `SealTests.DatabaseThatLostItsLastSeals_IsNotSealedAgain_UntilSomebodySaysWhy`, `RestoredDatabaseTests` |
| The application has no right on the seals, and the auditor changes none | `SealTests.Application_HasNoRightOnTheSeals`, `SealTests.Auditor_ChangesNoSeal` |
| The audit is only added to: neither the application nor the auditor changes or deletes a row, or goes around the policies | `AuditStoreTests.Application_NeitherChangesTheAudit_NorGoesAroundIt`, `AuditStoreTests.Auditor_ReadsTheAudit_AndNothingMore`, `AuditStoreTests.RightThatArrivesByAnotherRole_StopsTheMigrator`, `AuditStoreTests.PolicyChangedByHand_StopsTheMigrator`, `AuditStoreTests.Auditor_NeverRunsAnythingAsTheOwner`, `AuditStoreTests.Entry_IsOfTheTransactionThatWritesIt`, `AuditStoreTests.MigratorThatStopsHalfWay_LeavesNobodyAFunctionOfTheOwner` |
| A tenant reads its own entries and never an address, writes for no other, and what is of no tenant is read only by the auditor | `AuditStoreTests.Tenant_ReadsItsOwnEntries_AndNeverTheAddress`, `AuditStoreTests.Work_WritesInTheNameOfNoOtherTenant`, `AuditStoreTests.EntryOfNoTenant_IsWrittenByWorkOfNone_AndReadOnlyByTheAuditor` |
| A period of the audit ends alone, never before thirty days, and one that is missing stops nobody | `AuditStoreTests.PeriodThatIsOver_GoesAlone`, `AuditStoreTests.WhatIsYoung_IsDroppedByNobody`, `AuditStoreTests.EntryOfNoPeriod_IsKept_AndItsPeriodIsNotForced`, `AuditStoreTests.PeriodsAskedForTwiceAtOnce_AreMadeOnce` |
| Neither the Migrator nor a period that comes or goes cancels or holds back the work of anybody | `AuditStoreTests.Migrator_RunAgain_WaitsForNobodyWhoIsWriting`, `AuditStoreTests.PeriodsThatComeAndGo_CancelNobodysWork` |
| A person who is erased leaves in the audit what they did, and nothing of themselves | `AuditStoreTests.PersonWhoIsErased_LeavesWhatTheyDid_AndNothingOfThemselves`, `EraseActorTests`, `AuditRepetitionsTests.WhoeverIsErased_LeavesWhatWaitsToBeToldToo` |
| The audit names a part that a date tells apart as it writes that date, `2026-12-29` | `AuditReaderTests.PartKeyedByAMoment_IsToldAsItsValueIs` |
| The audit never keeps a secret, a personal value or one nobody classified, and what it keeps is a reviewed list | `AuditFieldsTests`, `AuditListTests`, `ContractSnapshotTests.WhatTheAuditKeeps_MatchesTheCommittedSnapshot` |
| The application never writes a read-only global table | `GlobalTableTests.ReadOnlyGlobalTable_IsNeverWrittenByTheApplication`, `GlobalTableTests.ReadOnlyGlobalTable_ThatHadMoreRights_LosesThem_WhenTheMigratorRuns`, `GlobalTableTests.ReadOnlyGlobalTable_WrittenThroughAnotherRole_StopsTheMigrator`, `GlobalTableConventionTests.ReadOnlyGlobalEntity_ThatPointsToAWritableOne_IsNeverDeletedWithIt` |
| The application saves a writable global row with no tenant, and a global table is never left filtered | `GlobalTableTests.GlobalRow_IsSavedByTheApplication_WithoutATenant`, `GlobalTableTests.GlobalTable_ThatKeptRowLevelSecurity_StopsTheMigrator` |
| A row every business reads, written on a person's request, does not say who wrote it; who it was is kept where the application adds and never reads | `GlobalTableTests.GlobalRow_WrittenOnAUsersRequest_DoesNotSayWhoWroteIt`, `GlobalTableTests.GlobalRow_WrittenByThePlatform_NamesNoPerson`, `GlobalTableTests.WhoWroteAGlobalRow_IsNeitherReadNorChangedByTheApplication`, `GlobalTableTests.WhoWroteAGlobalRow_ReadThroughAnotherRole_StopsTheMigrator`, `GlobalTableTests.WhoWroteAGlobalRow_ThatHadMoreRights_LosesThem_WhenTheMigratorRuns`, `GlobalTableTests.GlobalRow_DeletedByAPersonInNoBusiness_IsRecordedWithNoBusiness`, `GlobalTableTests.ChangeOfAGlobalRow_ThatFails_LeavesNoRecord` |
| A global table has no relationship to a tenant's row, no personal data unless it is private, and no table shared with a tenant's entity, and deleting its row deletes nothing of a tenant | `GlobalTableConventionTests.GlobalEntity_ThatPointsToATenantOne_IsRefused`, `GlobalTableConventionTests.RowEveryoneReads_WithPersonalData_IsRefused`, `GlobalTableConventionTests.GlobalEntity_ThatSharesATableWithATenant_IsRefused`, `GlobalTableConventionTests.TenantEntity_MayPointToAGlobalOne` |
| A person of no business is stored encrypted, found the same from any business, and shares no hash with a tenant's row | `PrivateTableTests.Person_IsStoredEncrypted_AndLoadsBack_WithNoTenant`, `PrivateTableTests.Person_IsFoundTheSame_WhicheverBusinessTheWorkRunsIn`, `PrivateTableTests.WhatAPersonOwns_IsStoredEncrypted_AndIsUniqueToo`, `PrivateTableTests.HashOfAPrivateValue_IsNotTheOneAnyTenantKeeps` |
| A unique personal value is one in the whole platform when its table is private, and one per tenant otherwise | `PrivateTableTests.SameUniqueValue_IsRefused_FromAnyBusiness`, `GlobalTableConventionTests.UniquePersonalLookup_IsUnique_InItsTenant_OrInTheWholePlatform`, `GlobalTableConventionTests.PersonalLookup_OfWhatIsNotPersonal_IsRefused`, `GlobalTableConventionTests.PersonalLookup_OfAPropertyOfSomethingElse_IsRefused` |
| No row every business reads points to a private one, what a private aggregate publishes carries no tenant, and a private row says who wrote it without telling the shared record | `GlobalTableConventionTests.RowEveryoneReads_ThatPointsToAPrivateOne_IsRefused`, `OutboxComposerTests.GlobalEvent_OfAPrivateAggregate_CarriesNoTenant_EvenWhenABusinessCausedIt`, `PrivateTableTests.PrivateRow_SaysWhoWroteIt_AndTheAuditCopiesNothingPersonal` |
| Reference data matches its file after every run of the Migrator, all of it or none, and changes no tenant's row and no private one | `GlobalTableTests.ReferenceData_IsBroughtBackToItsFile_AndWhatLeftItIsRetired`, `GlobalTableTests.ReferenceDataThatChangesATenantsRow_StopsTheMigrator`, `GlobalTableTests.ReferenceDataThatAddsAPrivateRow_StopsTheMigrator`, `GlobalTableTests.ReferenceDataThatFails_LeavesNothingBehind_AndStopsTheMigrator` |
| What a query reads is of one moment, however many statements it takes | `PersistenceConventionTests.Query_SeesOneMoment_HoweverManyStatementsItTakes`, `BranchTests.ListWhileBranchesComeAndGo_NeverFails` |
| An instant that is told is the one that is kept: the clock counts as the database does | `KeptTimeTests`, `LifeTests.InstantThatOthersHear_IsTheOneThatIsKept` |
| `Version` is the concurrency token, and a child moves it | `PersistenceModelTests.EveryAggregate_MapsVersionAsItsConcurrencyToken`, `PersistenceConventionTests.ChangingOnlyAChild_IncrementsTheRootVersionOnce` |
| What a save costs grows with what it saves: the entities are compared once, and no part is compared with every other entity | `ModuleSaveInterceptorTests.ManyAggregates_AreFoundWithoutComparingEachPartWithAllOfThem`, `ModuleSaveInterceptorTests.Entities_AreComparedOnce`, `ModuleSaveInterceptorTests.WhatDependsOnTheTypeAlone_IsWorkedOutOnce`, `PersistenceConventionTests.UnitOfWork_ComparesWhatItLoadedOnce_AndLeavesTheContextAsItWas` |
| A stale version answers 412, also when nothing would change, and a conflict 409 | `ProfileTests.OldVersion_IsRefused_ThoughNothingWouldChange`, `IfMatchTests.IfMatch_WithAStaleVersion_Answers412_AndChangesNothing`, `GlobalTableTests.Deletion_OfAnAggregateAtAnotherVersion_IsRefused_AndDeletesNothing`, `IfMatchTests.ConcurrentChange_ThatSurfacesWhenTheUnitOfWorkIsSaved_Answers409_AndChangesNothing` |
| The version a caller sends is judged against the aggregate the command names, and never against what changes with it | `ModuleSaveInterceptorTests.VersionTheCallerSends_IsOfTheAggregateThatTheCommandNames`, `PlaceTests.OldVersionOfABranch_IsRefused_ThoughItIsTheOneOfItsSchedule` |
| A part of a command may be written before the rest, which commits with it or not at all, and the version that a caller sends is not of it | `WriteFirstTests`, `UnitOfWorkTests.PartThatIsWrittenFirst_IsOfNoVersionOfTheCaller` |
| What was answered to a request with an `Idempotency-Key` is kept only as ciphertext | `IdempotencyStoreTests.Answer_IsStoredOnlyAsCiphertext_ThatOpensInNoOtherKey` |
| A closed list of values is sent by a name, and never by a number | `HoursTests.DayThatIsNoneOfThoseThereAre_IsRefused` |
| What several people edit is never replaced by one who does not say which version they saw: 428 | `IfMatchTests.WithoutTheIfMatchThatIsRequired_Answers428_AndNobodyLosesTheirWork`, `IfMatchTests.TwoWhoSawTheSameText_AreNotBothHeard` |
| What a business writes is read in every language of the catalogue, though the system speaks fewer, and the answer says which one it is in | `ContentLanguageTests.WhatABusinessWrites_IsReadAndTranslatedInEveryLanguageOfTheCatalogue`, `DescriptionTests.Reader_GetsWhatABusinessWroteInTheirLanguage_ThoughTheSystemDoesNotSpeakIt` |
| A machine never replaces what a person translated, nor answers for an original that changed; what a person wrote stays and says that it is outdated | `TranslatedTextTests`, `DescriptionTests.ChangeOfTheOriginal_KeepsWhatAPersonTranslated_AndSaysItIsOutdated` |
| A text with no context is refused, and nothing is paid for it | `TextContextTests.Text_ThatDoesNotSayWhatItIsAndWhatSurroundsIt_IsRefused`, `FacadeTests.WhatIsMissing_IsRefused_AndNothingIsPaid` |
| The same text with the same context is paid once for every business, and a language that fails holds back no other | `TranslationDeskTests`, `FacadeTests.WhatOneBusinessPaidFor_IsNotPaidAgainByAnother`, `TranslateNowTests.LanguageThatFails_IsSaid_AndAskingAgainPaysOnlyForThatOne` |
| Nobody asks for a translation with a transaction open | `FacadeTests.ModuleThatAsksInsideItsTransaction_IsRefused_AndNothingIsPaid` |
| No text of a business and no key is logged when a translation fails | `DeepLGatewayTests.Refusal_SaysWhetherAskingLaterIsWorthIt_AndIsLoggedWithoutTheText` |
| A text that changes several times in a minute is translated once, as it was at last, whatever the order its requests arrive in | `TranslationRequestTests`, `RequestTests.ThreeQuickChanges_AreOneTranslation_WhateverTheOrderTheyArriveIn` |
| While nobody translates, a request is asked again for a day, later each time, and then says which languages failed; nothing of it stays | `TranslationRequestTests.LanguageNobodyAnswered_IsAskedAgain_LaterEachTime`, `RequestTests.WhileNobodyAnswers_ItWaits_AndIsToldWhenSomebodyDoes`, `RequestTests.AfterItsDay_ItSaysWhichLanguageFailed_AndIsForgotten` |
| Whoever runs the platform is told when the translator is nearly out of balance, when texts are not translated and when much more is spent than usual | `AlertRuleTests`, `MetricTests.Balance_IsLookedAtByTheJob`, `RequestTests.RequestThatWaitsForMoreThanAnHour_IsAPersonsBusiness` |
| A request whose message was lost is taken up again, and one of a text that is no longer translated on its own is withdrawn before anybody pays | `RequestTests.RequestWhoseAlarmWasLost_IsWokenByTheJob_AndOneThatIsNotLateIsLeft`, `TranslateOnItsOwnTests.TextThatIsNoLongerTranslatedOnItsOwn_IsNotPaidFor` |
| Many texts at once are translated one after another, at the pace the translator takes from every process together, and none is further away for having waited | `TranslationDeskTests.WithNoRoomForMoreCalls_NobodyIsAsked_AndItSaysHowLongToWait`, `TranslationRequestTests.WaitingForRoom_IsNoFailedTry_AndIsNeverLong`, `DeepLAllowanceTests` |
| Two workers never pay for one language at once, and what one that died had is translated later | `TranslationRequestTests.Language_IsOfWhoTookIt_UntilItsTimeEnds`, `RequestTests.WhatAWorkerThatDiedHad_IsNotPaidTwiceAtOnce_AndIsTranslatedLater` |
| A language that is turned off in one text is read in the original, asked of no machine and written by nobody, and comes back with what it had | `TranslatedTextTests.LanguageTurnedOff_ReadsTheOriginal_AndIsAskedOfNoMachine`, `TranslatedTextTests.RegionTurnedOff_ReadsTheOriginal_AndTheOtherOneIsNotTouched`, `TranslatedTextTests.LanguageTurnedOnAgain_ReadsWhatItAlreadyHad`, `TranslatedTextTests.LanguageTurnedOff_StaysSo_WhenTheTextIsAnother` |
| A text has no more translations than there are languages somebody is shown | `KnownLanguagesTests.Language_IsRead_WhenABusinessIsReadInExactlyThatOne`, `ProfileTranslationTests.WhatMakesNoSense_IsRefused`, `DescriptionTests.TranslationNobodyWouldRead_IsRefused` |
| A mark that joins letters is taken only where Unicode says that it changes what is seen | `JoinerContextTests`, `WrittenTextTests.JoinerThatNobodySees_IsNotPlain`, `WrittenTextTests.JoinerThatIsSeen_IsPlain` |
| What a machine answers is shown only when a person could have written it | `TranslatedTextTests.WhatAMachineAnswers_IsTaken_OnlyWhenAPersonCouldHaveWrittenIt`, `WrittenTextTests` |
| A text that is taken away does not travel once more to withdraw its translation | `WithdrawalTests`, `EditProfileHandlerTests.TextThatIsTakenAway_WithdrawsWhatWaitsForIt` |
| A text its business wants as it was written is the same in every language, and loses no translation by it | `TranslatedTextTests.For_AnOriginalText_IsTheSameInEveryLanguage`, `DescriptionTests.OriginalText_IsReadTheSameInEveryLanguage_AndLosesNothingByIt` |
| A picture is uploaded straight to the store, once, of the type and size that were said, and nobody reads it without a signature | `RequestPictureTests` |
| A business asks for so many pictures a day, used or not, and so many that wait to be used | `RequestPictureTests.WhoeverAskedForManyToday_WaitsForTomorrow`, `RequestPictureTests.WhoeverAsksForManyAndUsesNone_WaitsUntilTheyAreForgotten` |
| A module that uses a picture is told where anybody sees it, or why nobody will, twenty minutes later at the latest; another use and another business find it missing | `UsePictureTests`, `PhotoTests` |
| Whatever the order the messages arrive in, a picture ends as the last change of whoever uses it says, and one that is seen is never deleted for having been chosen again | `UsePictureTests.MessagesThatArriveInAnotherOrder_EndInTheLastOne`, `PictureTests.ChangeThatIsNotNewer_IsIgnored`, `PhotoTests.PhotoThatIsSeen_ChosenAgain_IsNotPreparedAgain_AndTheOtherIsLeft` |
| A business that is closed or suspended shows no picture, also one that was being prepared, and shows them again when both are over; one is said to be ready only when it can be seen | `BusinessTests`, `GalleryTests` |
| A picture that is prepared twice stays hidden when the business closed in between, also when the store fails or the host stops halfway, and its use is told once | `BusinessTests.PictureThatIsPreparedTwice_IsNotSeen_WhenTheBusinessClosedInBetween`, `CutShortTests` |
| No picture is kept for longer than it is used: one that nobody used goes in a day, one that was taken away in thirty, with every file, also of a business that is closed | `DeletePicturesTests`, `PictureTests` |
| A business that is erased leaves no file, in private or in public, and nobody else loses one; one that cannot be erased stops no other | `EraseFilesTests` |
| Who opens the pictures is asked once for each message, with a secret that never travels in the clear, and an answer nobody expected is none | `WorkerPicturePreparerTests` |
| A host does not start with one bucket for what is private and what is public, nor with a store it reaches in the clear | `StoreOptionsTests` |
| What is stored of a translated text keeps its format, and its fingerprint never changes | `TranslatedTextConverterTests`, `TranslatedTextTests.Fingerprint_NeverChanges_BecauseItIsStored` |
| A context maps only its own schema | `PersistenceModelTests.EveryTable_LivesInTheModuleSchema` |
| No foreign key goes from one schema to another | `SchemaTests.NoForeignKey_GoesFromOneSchemaToAnother`, `SchemaTests.ForeignKeyThatDoes_IsFound` |
| A row never hangs from the row of another tenant: a key between two tables of a tenant carries the tenant | `SchemaTests.EveryForeignKey_BetweenTwoTablesOfATenant_CarriesTheTenant`, `GlobalTableConventionTests.TenantEntity_PointsToAnotherOfItsTenant_WithTheTenantInTheKey`, `TenantIsolationTests.PartOfOneTenant_NeverHangsFromTheWidgetOfAnother`, `TenantKeyShapesTests` |
| The key of a table that already has rows is changed without a lock, and that is undone and done again | `MigrationsUndoneTests.KeyThatCarriesTheTenant_IsUndone_AndDoneAgain` |
| No module queries the schema of another | `SchemaTests.NoModule_CarriesSqlOfAnotherSchema`, `SchemaTests.SchemaOfAnother_IsFound_WhereverSqlNamesIt`, `StatementTests.ModuleThatQueriesTheSchemaOfAnother_FailsWhateverTestRunsIt` |
| What a route asks the database is counted, without what others do at once, and a table read whole is seen | `StatementTests` |
| Query services never track, and query handlers use no repository | `FRAPPE1017`, `BuildingBlockReferenceTests.QueryHandlers_Never_UseRepositories` |
| Modules never touch a cache library | `AdapterTests.Library_IsReferencedOnlyByItsAdapter` |
| A cache key names its tenant, or says it is global, and no use case names the tenant of one | `CacheKeysTests.WorkWithNoTenant_HasNoKeys`, `CacheKeysTests.GlobalKey_IsTheSame_InEveryTenantAndInNone`, `HandlerTests.NoUseCase_NamesTheTenantOfACachedValue` |
| What one replica keeps in the cache is read whole by another, tuples too | `SharedValueTests.Tuple_IsReadWhole_ByAnotherReplica` |
| What is remembered for every tenant is found only by whoever has all of its content, and its key does not say it | `ContentKeyTests`, `CacheWithoutValkeyTests.WhatIsRememberedOfAContent_IsRecalledByItsKeyAlone` |
| The work of a tenant reads a global cached value and keeps none, and still drops one | `CacheWithoutValkeyTests.WorkOfATenant_ReadsAGlobalValue_KeepsNone_AndStillDropsOne`, `CacheWithoutValkeyTests.WhatATenantCreatesForAGlobalKey_ReachesNoOtherCallerAtTheSameTime`, `CacheWithoutValkeyTests.WorkWithNoTenant_CreatesAGlobalValue` |
| The code of a division or a locality is never given to the other, even once it is retired: whoever stored it would read something else | `CatalogueLoadTests.CodeThatWasOfOneThing_IsNeverGivenToTheOther_EvenOnceItIsRetired` |
| PostgreSQL itself refuses a second default currency or time zone of a country, and a place, or a holiday calendar, that hangs from a place of another country or from none; a new default still takes the place of the old one | `CatalogueKeyTests`, `CatalogueLoadTests.CountryWhoseDefaultsChange_HasTheNewOnes`, `CatalogueKeyMigrationTests` |
| A country, with its holidays, arrives from reviewed files alone, and a file that contradicts itself loads nothing | `CatalogueLoadTests.CountryMadeOfFilesAlone_IsServedWithItsOwnLevels_AndWhatLeavesItsFilesIsRetired`, `CatalogueLoadTests.FileThatContradictsItself_StopsTheMigrator_AndNothingOfItIsLoaded`, `CatalogueLoadTests.LocalitiesThatContradictTheirDivisions_StopTheMigrator_AndNothingOfThemIsLoaded`, `CatalogueLoadTests.HolidaysOfACountryMadeOfFilesAlone_AreItsOwnCategoriesAndRules`, `ZedlandHolidayTests`, `CatalogueLoadTests.HolidayFileThatContradictsItself_StopsTheMigrator` |
| A division and a locality are two things, each read only under its country; a code of another country, or of the other of the two, is not found; a division holds the localities of every level below it, however many its country has, and those it governs | `DivisionRouteTests.DivisionThatIsNotOneOfThatCountry_IsNotFound`, `DivisionRouteTests.Division_IsNotServedOutsideItsCountry`, `LocalityRouteTests.LocalityThatIsNotOneOfThatCountry_IsNotFound`, `LocalityRouteTests.List_OfAProvince_HoldsTheLocalitiesOfEveryDivisionBelowIt`, `LocalityRouteTests.List_OfAMunicipality_HoldsTheLocalitiesItGoverns_WhichNoDivisionBelowItHolds`, `CatalogueLoadTests.LocalitiesOfACountryMadeOfFilesAlone_AreFoundUnderAnyLevelAboveThem_HoweverDeep` |
| A division or a locality comes with every place it names by code and name, and with the divisions above it from the nearest one, however many levels its country has: a list is shown without asking for anything else | `LocalityRouteTests.Locality_IsInADivision_NamesItsGovernment_AndInheritsItsTimeZone`, `DivisionRouteTests.Division_IsReadHoweverItsCodeIsWritten_AndHasNoLinkButItsParent`, `CatalogueLoadTests.LocalitiesOfACountryMadeOfFilesAlone_AreFoundUnderAnyLevelAboveThem_HoweverDeep` |
| A request in a language the names are not written in gets them in the default one, and `Content-Language` says which | `CountryRouteTests.LanguageTheNamesAreNotWrittenIn_GetsThemInTheDefaultOne_AndTheAnswerSaysWhichItIs` |
| A year's holidays come from the official file when it is published and from the rules of the law otherwise, a moved holiday keeps its key and the day it commemorates, and a run that changes nothing announces nothing | `HolidayJobTests.OfficialYears_ComeFromTheMinistry_AndAYearItHasNotPublished_FromTheRulesOfTheLaw`, `HolidayJobTests.RunThatChangesNothing_PublishesNothing_AndAnUnchangedFileIsNotDownloadedAgain`, `HolidayJobTests.DecreeThatMovesAHoliday_IsAnnouncedAsMoved_UnderTheSameKey`, `HolidayJobTests.HolidayTheFileNoLongerNames_IsAnnouncedAsRemoved_AndTheDayItLeavesAsAdded`, `CalendarComposerTests`, `RuleDateTests`, `HolidayRuleTests` |
| A source that would change a past day, its date or its category, or take many future holidays away changes nothing and fails the run, unless a person accepted that version; a source that is down or unreadable takes nothing, and one that stays silent for two days fails the run | `HolidayJobTests.FileThatTakesMostHolidaysAway_ChangesNothing_AndFailsTheRun`, `HolidayJobTests.FileOfAnotherYear_IsNotUsed_AndFailsTheRun`, `HolidayJobTests.MinistryThatIsDown_LeavesTheYearAsItWas_AndTheRunGoesOn`, `HolidayJobTests.MinistryThatOpensAFileAndNeverSendsIt_IsGivenUp_AndTheRunGoesOn`, `HolidayJobTests.AnswerThatIsNotAHolidayFile_IsNotUsed_AndFailsTheRun`, `HolidayJobTests.SourceSilentForTwoDays_FailsTheRun_AndTheYearKeepsFollowingTheLaw`, `HolidayCalendarTests`, `OfficialReadingTests` |
| A holiday is named in every language a business writes in | `CatalogueReaderTests.EveryNameOfAHoliday_IsInEveryLanguageOfTheCatalogue`, `HolidayJobTests.Holiday_IsNamedInTheLanguageOfWhoeverReads` |
| A holiday, a calendar and a missing year name their place by code, name and level, the country included | `HolidayRouteTests.PlaceOfACalendar_ComesWithItsNameAndItsLevel_SoNobodyAsksForItAgain` |
| A year or a place with no calendar is declared missing, never shown as free of holidays; a province or a capital keeps the days that could be read in its own law, and each rule must name that law | `HolidayRouteTests.YearWithNoCalendar_IsDeclaredMissing_NotFreeOfHolidays`, `FacadeTests.Facade_ListsTheHolidaysOfAPlace_AndTheYearsItHasNoCalendarFor`, `HolidayJobTests.ProvinceAndCapital_HaveTheCalendarOfTheirOwnLaw_AndAPlaceWithNone_IsDeclared`, `CatalogueLoadTests.HolidayOfADivision_MustNameADivisionOfItsCountry_AndTheLawItIsWrittenIn`, `CatalogueLoadTests.CorrectionOfADivision_MustNameThePlaceOfItsHoliday_AndTheLawOfADayItAdds`, `ZedlandHolidayTests.DivisionThatLeavesTheFile_HasItsCalendarsClosed_AndItsHolidaysAnnouncedAsRemoved` |
| A place that leaves the holiday file and comes back goes on with the versions of its calendars, so whoever keeps only the latest state misses nothing | `ZedlandHolidayTests.DivisionThatComesBackToTheFile_HasItsHolidaysAgain_AtALaterVersionOfTheSameCalendar`, `ZedlandHolidayTests.RetiredCalendar_IsClosedAgainIfAnOlderReleaseFilledIt_AndThenLeftAlone` |
| An address is suggested by the first provider of its country that is ready, within its cap and in reach; the next one answers otherwise, and a suggestion is resolved only by the provider that gave it | `AddressTests.Text_IsSuggestedByTheFirstProvider_AndTheChosenOneBecomesAnAddressWithOurLocality`, `AddressTests.FirstProviderDown_TheNextOneAnswers_AndResolvesItsOwnSuggestion`, `AddressTests.FirstProviderThatNeverAnswers_IsGivenUpWithinItsTime`, `AddressTests.SuggestionOfAProviderThatIsDown_IsNotGivenToAnother_AndAnUnknownOneSaysSo`, `KeylessAddressTests.ProviderWithNoKey_IsSkipped_NotCalled_AndNotCounted`, `AddressHandlerTests.FirstProviderThatIsReady_Answers_AndTheSuggestionCarriesItsName` |
| The calls to an address provider are capped per day for the whole platform and one origin is limited per minute; with no provider left the answer is empty and says why, never an error | `AddressTests.CapOfTheDayReached_TheProviderIsNotCalledAgain_AndTheNextOneAnswers`, `AddressTests.NoProviderLeft_AnswersNoSuggestions_WithTheReason_NotAnError`, `KeylessAddressTests.OneOrigin_IsLimitedAcrossTheTwoRoutes_AndARefusedRequestCallsNoProvider`, `AddressHandlerTests.CapOfTheDay_IsCountedPerOperation_AndTheCallPastItIsNotMade`, `AddressTests.RequestsAtOnce_NeverTakeMoreThanTheCap`, `AddressTests.CapOfResolutionsReached_SaysSo_AndTheProviderIsNotCalled`, `AddressHandlerTests.DayOfTheCap_IsTheOneOfUtc_AndACallAfterMidnightIsCountedInTheNext` |
| A call to an address provider that could not be counted is not made, and the request fails; it is never told as a cap reached | `AddressHandlerTests.CallThatCouldNotBeCounted_FailsWithItsError_NeverAsACapReached_AndNobodyIsAsked` |
| An address provider is asked once per request, with no retry, so a call counted against the cap of the day is one call that left | `PatientAddressTests.ProviderThatFails_IsCalledOnce_SoTheCountOfTheDayIsTheCallsThatLeft`, `AddressHandlerTests.RequestThatRunsAgain_HasTheAnswerAlready_AndNeitherPaysNorCountsAnother` |
| A call whose gateway names its path by a template is logged and traced by that template, never by the path, and no call is recorded with its query | `GatewayRequestTests.CallOfAGateway_IsLoggedByTheTemplateOfItsPath_WhateverBecomesOfIt`, `ApiEdgeTests.CallWhoseGatewayNamedItsPath_IsTracedByThatName_AndACallWithNoName_AsItWent` |
| What a browser says of itself is in no trace | `ApiEdgeTests.Request_IsTraced_WithoutWhatItsBrowserSaysOfItself` |
| A field an address request does not have is refused and named, so nothing a client sends is ignored in silence | `AddressTests.FieldThatIsNotOneOfTheRequest_IsRefused_AndNamed_BeforeAnyProviderIsCalled` |
| No address is kept or logged, and neither an address nor a provider's key travels in a URL | `AddressTests.NothingOfAnAddress_IsKept`, `AddressTests.NothingOfAnAddress_NorTheKey_IsLogged_WhateverTheProvidersDo`, `AddressTests.WhatLeavesThePlatform_CarriesTheKeyInAHeader_AndTheTextInABody_NeverInAUrl`, `AddressOptionsTests.Google_IsReachedOverTlsOnly_WithAKeyThatFitsAHeader` |
| A suggestion id that no provider of the country could have given is answered as unknown: nobody is called and nothing is taken from the cap of the day | `AddressTests.ReferenceNoProviderCouldHaveGiven_IsUnknown_CallsNobody_AndTakesNothingFromTheCap`, `AddressHandlerTests.ReferenceItsProviderNeverGave_IsUnknown_WithNoCall_AndNothingTakenFromTheCap` |
| An address is asked for under a country of the catalogue: any other is not found, and one that names no provider answers empty and says so | `AddressTests.CountryTheCatalogueDoesNotHave_IsNotFound_AsUnderAnyRouteOfACountry`, `AddressHandlerTests.CountryThatNamesNoProvider_IsNotSupported_ForEitherRequest` |
| A locality a provider names is the one whole locality of that name under the division of that name; two of them, or none, give the address with no locality | `AddressTests.NameOfALocalityAndOfAPieceOfIt_IsTheWholeOne`, `AddressTests.NameThatIsTwoLocalitiesOfItsProvince_OrNone_GivesTheAddressWithNoLocality`, `ZedlandAddressTests.NameOfAPlace_IsTheOneWholeLocalityOfThatName_WhateverItsCodeLooksLike` |
| The HTTP client of each outside service of Geo is built not to follow a redirect | `ProviderClientTests.ClientOfAnOutsideService_IsBuiltNotToFollowARedirect` |
| The primary owner of a business is one of its owners, whatever the code does, and that is asked when the transaction ends | `PrimaryOwnerKeyTests` |
| A business, its owners, its card and its profile are saved together or not at all, and a profile is read by no other business | `CreateBusinessTests.WhatCannotBeSavedWhole_IsNotSavedAtAll`, `GetBusinessTests.Profile_IsReadByNobodyFromAnotherBusiness_NorFromNone` |
| A request to create a business that is sent again finds the one it made, many at once make one, and nobody passes their limit | `CreateBusinessTests.RequestWhoseAnswerWasLost_FindsItsBusiness_AndCreatesNoOther`, `CreateBusinessTests.SixFirstClicksAtOnce_MakeOneBusiness`, `CreateBusinessTests.LastPlace_IsTakenOnce_AndOneThatWasArchivedLeavesItsOwn` |
| Creating, reading, listing and changing businesses ask the database a number of times that a test holds, through an index, with thousands of others there | `BusinessStatementTests`, `OwnerStatementTests` |
| A profile changes only what is sent, `null` takes away what may be empty, and whoever did not see the last version changes nothing | `EditProfileTests`, `PartialRequestTests` |
| What a business writes is translated to every language on its own, a language turned off is not paid for, and what a person wrote is not replaced | `ProfileTranslationTests`, `ProfileTests` |
| Whoever edits a text is shown every language they may write it in, also one that nobody translates to on its own | `ProfileTranslationTests.LanguagesThatAreListed_AreTheOnesThatMayBeWritten` |
| The provider that translates is told what the text is and never the name of the business | `ProfileTranslationTests.Provider_IsToldWhatTheTextIs_InItsLanguage_AndNotWhoseItIs` |
| What a business writes of itself is there to be seen: no character that hides a name, or where a link or a mail goes | `ProfileValueTests` |
| A business sees its logo once it is ready and learns why it was refused; the one before stays until then, and a business that is not open gives no address of it, not to support either | `LogoTests`, `SupportCommandTests.ShownBusinessThatIsNotOpen_GivesNoAddressOfItsLogo` |
| The mails of a business carry its logo, and the one of Frappé when it has none | `MailLogoTests` |
| Somebody is woken up when nobody can work because who owns a business is not read, and told when businesses are made up or invitations reach nobody | `AlertRuleTests`, `OwnerAuthorizerTests.DatabaseThatDoesNotAnswer_IsCounted_AndNobodyIsLetIn` |
| The names of the types are read in more languages than the system speaks, and the answer says which one they are in | `ListBusinessTypesTests.Types_AreInTheLanguageOfWhoeverReads`, `ListBusinessTypesTests.Answer_SaysTheLanguageItsNamesAreIn_AndAnErrorTheOneOfTheSystem` |
| Jobs and messages know which businesses are open and which are kept, from the businesses themselves | `BusinessDirectoryTests` |
| Whoever reads the address an invitation was sent to becomes an owner, and nobody else; the link is good once, for seven days, and only in a business that is open | `InvitationTests` |
| Nobody makes the link of an invitation without the key of the platform, and one that nobody made is found out before the database is asked | `KeyedInvitationLinksTests`, `OwnerStatementTests.OpeningALink_AsksOnce_AndOneNobodyMadeAsksNothing` |
| Owners invited, accepted, cancelled and removed at once take turns: there are never more than ten places, nor two invitations for one address, and PostgreSQL refuses the second one by itself | `InvitationRaceTests`, `InvitationRaceTests.SecondOpenInvitationOfAnAddress_IsNotSaved` |
| Whoever says no to an invitation is not named in what the business keeps on record | `InvitationTests.SomebodyWithAnAccount_SaysNo_AndMayBeInvitedAgain`, `OwnerTests.WhoeverSaysNo_IsToldOnce_WhenTheBusinessSettles` |
| Nobody sends more than five invitations a day to a mailbox, however they write its address, nor more than a hundred in all | `InvitationAllowanceTests`, `MailboxTests`, `RetriedInvitationTests` |
| A mail is whole in one language and says which one: English when nobody wrote the one of whoever reads it | `OwnerInvitationMailTests` |
| Whoever invites is not told whether the address has an account | `InvitationTests.WhoeverInvites_IsNotToldWhetherTheAddressHasAnAccount` |
| What a mail tells to every owner of a business, or to whoever invited somebody, goes to none who left before it does | `MailOfWhoeverLeftTests` |
| A mail about a branch goes only to who owns its business when it leaves, and only while nothing was decided after what it tells | `BranchClosedComposerTests.WhoeverIsNoOwnerAnyMore_IsToldNothing`, `BranchClosedComposerTests.LastDay_IsToldOnce_WhenItIsTakenBackAndChosenAgain`, `BranchClosedComposerTests.LastDayTakenBack_IsNotTold_OnceItWasClosedAndOpenedAgain` |
| A name that looks like an address on the web is never a link in a mail | `UnlinkedTests`, `InvitationTests.NameThatLooksLikeALink_IsOnlyTextInTheMail` |
| Whoever stops being an owner is out with their next request, and nobody is kept in by a business that is closing or suspended | `OwnersTests` |
| A business passes only to one of its owners, who accepts in seven days with their password; whoever hands it over stays, and there is always one primary owner, whatever happens at once | `OwnershipTransferTests`, `OwnershipTransferTests.AcceptedAndRemovedAtOnce_ThereIsOnePrimaryOwner_AndTheyAreAnOwner` |
| A business that was closed is only looked at and may be opened again for thirty days, its owners are reminded once a week before, and the clock archives it | `ClosingTests`, `SettleBusinessTests.ClosedBusiness_IsRemindedOnce_AndThenArchived` |
| Whatever is accepted while a business is closed, nobody comes in after it was | `ClosingTests.ClosedAndAcceptedAtOnce_NobodyIsLeftHalfWay` |
| A business that support suspends is only looked at, its owners are told one reason of a short list and never what support wrote, and it works again when that is lifted | `SupportCommandTests.SuspendedBusiness_IsOnlyLookedAt_AndItsOwnersAreToldOneOfTheReasons`, `SupportMailTests.EachReason_HasItsWords` |
| What support looks at and changes is in the audit, with who and why | `SupportCommandTests.ShownBusiness_SaysItsOwnersByTheirIds`, `SupportCommandTests.RaisedLimit_LetsThatPersonHaveMore` |
| Support undoes what was decided from a stolen account and by whoever had the business because of it, and nothing that its owner or another primary owner did, also when the business was passed on since: it stays with whoever has it | `UndoTakeoverTests`, `StolenAccountTests` |
| Once a stolen account is given back, nobody comes in by what was sent in its name, and what its owner sends since is good | `StolenAccountTests.AccountGivenBack_NobodyComesInByWhatWasSentInItsName`, `StolenAccountTests.AccountGivenBack_WhatSheSentSince_IsStillGood` |
| Whoever accepts late what was sent from a stolen account loses it, and whoever got the business later in good faith keeps it | `StolenAccountTests.BusinessAcceptedAfterTheAccountWasGivenBack_IsHersAgain`, `StolenAccountTests.BusinessThatCameBackAndSheHandedOverLater_StaysWithWhoeverHasIt` |
| A command of support whose answer is lost is told as done, and is done once | `RetriedSupportTests` |
| A business that is erased leaves its id, and nothing else in any table of its module | `EraseBusinessTests` |
| A business is offered to one person, and closed, five times a day at most, because each one is a mail | `OwnershipTransferTests.SixthOfferOfTheDay_ToTheSamePerson_WaitsForTomorrow`, `ClosingTests.SixthClosureOfTheDay_WaitsForTomorrow` |
| Whoever offers a business is told at once, in case it was not them; nobody is told of an offer that is over, nor of one as if it were the next | `OwnershipTransferComposersTests`, `OwnershipTransferTests.Business_PassesToWhoeverAccepts_AndBothAreTold` |
| An invitation that expired or was refused is ended by the clock inside of its business and on record | `SettleBusinessTests` |
| A mail never says a later day than the one in which something expires, wherever its reader is: it says the day of UTC−12, since a business has no place | `LastSafeDayTests` |

## Messaging, sagas, external effects and jobs

| Guarantee | Proof |
| --- | --- |
| A relay that fails after the stream took a message, and a consumer that is killed, lose nothing and repeat nothing | `FaultInjectionTests` |
| What a killed relay had in hand waits for its lease, is sent again and has one effect; one that is told to stop gives it back at once | `SlowBrokerTests.RelayKilledAfterTheStreamTookItsMessages_LeavesThemToTheNext_WithOneEffect`, `GracefulShutdownTests.RelayThatWaitsForTheBroker_GivesItsRowsBack_BeforeTheHostStops` |
| A broker that is slow or frozen holds no connection, transaction or lock of the database, and what it acknowledged in time is not sent again | `SlowBrokerTests` |
| The messages of a unit of work are inserted together, one statement for each module and thousand messages | `OutboxWriterTests` |
| A row of an outbox is published by one relay at a time, and one that comes back late changes nothing | `OutboxClaimTests` |
| A host takes a message only when it has room for it, and the ones that wait to be tried again hold up no other | `WaitingPicturesTests` |
| Heavy work goes a few messages at a time, and holds up no other | `MessageCatalogTests.Subscriber_SaysHowManyItHandlesAtOnce`, `UsePictureTests.ManyPicturesAtOnce_ArePreparedFourAtATime` |
| A message the stream can never take is set aside, and the ones behind it arrive | `FaultInjectionTests.MessageTheStreamCanNeverTake_IsSetAside_AndTheOnesBehindItArrive` |
| Work that a deadlock ends is run again, and leaves one change, one entry in the audit, one message and one count | `DeadlockTests` |
| Nobody waits without end for what somebody else is changing: it is not run again, whoever asked is told to come back, and the same request works later | `WaitedTooLongTests`, `SaveOfSeveralTests`, `UnitOfWorkTests.RunThatWaitsInVain_IsNotRunAgain_AndSaysToComeBack` |
| Transient failures retry the whole schedule; permanent ones go straight to the dead letters | `MessagingTests.CodeDeclaredRetryable_IsRetriedTheWholeSchedule_ThenDeadLetteredWithItsCode`, `MessagingTests.UnexpectedException_OnEveryDelivery_DeadLettersAfterSixDeliveries`, `MessagingTests.DomainError_IsTerminatedOnTheFirstDelivery_AndDeadLetteredWithItsCode` |
| A subscriber names only error codes that exist | `FRAPPE1007` |
| An older snapshot that arrives late is dropped | `MessagingTests.LatestStateOnly_DropsAnOlderSnapshot_ButProcessesEqualReplayedAndUnversionedOnes` |
| Contracts change only by addition | `ContractSnapshotTests.MessageSchemas_MatchTheCommittedSnapshot`, `ContractComparerTests` |
| Every contract of every module is exported for review | `eng/scripts/check-scaffold.sh` |
| One consumer per asynchronous command, and no subscription to an event nobody emits | `MessagingTests.EveryAsynchronousCommand_HasExactlyOneConsumer`, `MessagingTests.EverySubscribedEvent_IsPublishedBySomeone` |
| Private messages stay private | `MessagingTests.Contracts_NeverDeclareAModulePrivateMessage`, `MessagingTests.CommandsAndModulePrivateMessages_AreConsumedOnlyByTheirOwnModule` |
| Sagas see other modules only through Contracts | `ModuleShapeTests.EveryModuleLayer_ReferencesOnlyWhatTheMatrixAllows` |
| Quartz is known only to the scheduler adapter | `JobTests.Quartz_IsReferencedOnlyByItsAdapter` |
| No message carries personal data, nor what is read of what a facade answered of a person while the message is written, but their id | `FRAPPE1015`, `MessagingTests.NoMessage_CarriesAPersonalValue` |
| Every wait of a saga has a timeout that something handles | `FRAPPE1008`, `FRAPPE1009` |
| A scheduled message that nobody handled is sent again for a day, with one effect, and one that waits is never deleted | `LostScheduledMessageTests`, `RetentionTests.Outbox_LosesRowsSevenDaysAfterTheyWerePublished_AndNeverAnUnpublishedOne` |
| NATS forgets a message after 7 days and a dead letter after 28, and never a scheduled one that waits | `MessageRetentionTests` |
| A consumer that falls behind, and a message that can never be published, are seen before anything is lost | `MessageRetentionTests.ConsumerThatStops_IsSeenFallingBehind_UntilItReadsAgain`, `MetricTests.RefusedMessage_IsCounted_AndDoesNotMakeTheOutboxLookOld`, `AlertRuleTests` |
| A measure that fails while the host stops does not end the host with an error | `GracefulShutdownTests.MeasureThatFailsWhileTheHostStops_DoesNotEndItWithAnError` |
| A host that has to stop while PostgreSQL is frozen does not wait for it, so its container is not killed | `FrozenDatabaseTests`, `PromptCancellationTests` |
| A host that is told to stop before it has started ends without an error | `FrozenDatabaseTests.ClockThatIsToldToStop_WhileItStarts_EndsWithoutAnError` |
| A saga completes, compensates on confirmation and survives each timeout | `CalibrateWidgetSagaTests`, `CalibrationTests.Timeout_AsksForTheCancellation_AndOnlyTheConfirmedReversalReleasesTheWidget` |
| An external effect follows its state table | `CalibrationStateTests`, `CalibrationTests.CancellationThatOvertakesItsCommand_PreventsIt`, `CalibrationTests.CommandPastItsDeadline_ExpiresWithoutCallingTheProvider` |
| A replay for a settled attempt causes no effect | `CalibrationTests.CommandReplayedForASettledAttempt_NeverReachesTheProvider` |
| A kill between the call and the commit records one effect | `CalibrationTests.KilledBetweenTheProvidersAnswerAndTheCommit_AsksBeforeItRepeats_AndHasOneEffect` |
| A message older than the provider's memory goes to the dead letters | `CalibrationTests.MessageOlderThanTheProvidersMemory_GoesToTheDeadLetters_WithoutACall`, `CalibrationTests.MessageScheduledLongAgo_IsAsOldAsItsDueTime` |
| External effects never run inside a unit of work | `FRAPPE1006` |
| An aggregate deleted in the unit of work that changed it still publishes what it raised | `MessagingTests.AggregateDeletedInTheUnitOfWorkThatChangedIt_StillPublishesWhatItRaised`, `OutboxComposerTests.DeletedAggregate_PublishesWhatItRaised_AtTheVersionAfterTheLastStored` |
| A unit of work that failed leaves no message for the next one | `ExternalEffectTests.MessageOfAUnitOfWorkThatFailed_IsNotSentByTheNextOne` |
| One failing tenant does not stop the others | `JobTests.OneFailingTenant_DoesNotStopTheOthers_AndItsRunIsDeadLettered` |
| Jobs refuses to start when nobody lists the tenants, and in every host the businesses are the ones | `HostRoleTests.Jobs_WithNobodyWhoListsTheTenants_RefusesToStart_AndSaysWhy`, `HostRoleTests.Jobs_AsksTheModuleOfTheBusinesses_WhichTenantsThereAre` |
| An event travels with no tenant only when its contract says it is global, and then it never names one | `GlobalMessageTests.GlobalEvent_LeavesWithNoTenant_AndItsSubscriberRunsInNone_Once`, `GlobalMessageTests.GlobalEvent_RaisedInsideATenant_NeverCarriesThatTenant`, `MessageEnvelopeTests.GlobalEnvelope_CarriesNoTenant_AndReadsBackEqual`, `MessageDescriptorTests.Event_IsGlobal_OnlyWhenItsContractSaysSo` |
| A message of a tenant that lost it is refused when it is written, when it is relayed and when it arrives; a global one that names a tenant is refused when it is relayed and when it arrives, and a tenant's aggregate cannot publish one | `GlobalMessageTests.MessageOfATenant_SentByWorkWithNoTenant_IsStillRefused`, `GlobalMessageTests.Relay_RefusesARowWhoseTenantIsNotWhatItsContractSays`, `GlobalMessageTests.Consumer_RefusesAMessageOfATenantThatNamesNone`, `GlobalMessageTests.Consumer_RefusesAGlobalEventThatNamesATenant_HoweverTheHeaderIsWritten`, `MessageEnvelopeTests.GlobalMessage_ThatNamesATenant_IsRefused`, `OutboxComposerTests` |
| A module-private message says it is global to travel with no tenant, no tenant's aggregate publishes one, and work of a tenant cannot send one itself | `OutboxComposerTests.GlobalModulePrivateMessage_IsOfAnyAggregateButATenants`, `OwnRouteTests.GlobalMessage_SentByWorkOfATenant_IsRefused_AndLeavesFromWorkOfNone`, `MessageCatalogTests.PrivateMessageWithNoPublisher_IsGlobal_WhenItSaysSo`, `OwnRouteTests.DelicateChange_WithAFreshProof_IsDone_AndItsMail_OfNoBusiness_SpeaksTheLanguageOfThePerson` |
| Work of no tenant tells each tenant by its name, only a job or whoever runs the platform does and never work that a request or a message started, and a run that fails tells nobody | `MessageToATenantTests` |
| A global event delivered twice has one effect, no saga handles one, and changing whether an event is global is a breaking change | `GlobalMessageTests.SameGlobalEventDeliveredTwice_HasOneEffect`, `SagaCatalogTests.SagaWiredWrong_IsRejected_AndToldWhy`, `ContractComparerTests.EventThatBecomesGlobal_OrStopsBeingGlobal_IsBreaking` |

## HTTP

| Guarantee | Proof |
| --- | --- |
| Minimal APIs only | `HttpTests.Endpoints_AreMinimalApis_NeverControllersOrFastEndpoints` |
| A missing registration fails the start | `RequiredDependenciesTests` |
| Two types of one name are never described as one in the document of the API | `SchemaNamesTests` |
| Every field that is wrong by itself is answered at once, with its path, up to a hundred of them, and then every one that only the platform can judge | `EndpointTests.Post_WithSeveralInvalidFields_Answers400_ListingEveryErrorWithItsPath`, `RequestValidatorTests` |
| A body that cannot be read is answered in the platform's shape: one list of fields, the one that failed, and nothing of .NET | `UnreadableRequestTests.Body_ThatCannotBeRead_Answers400_RunsNothing_AndHoldsNoKey`, `AddressTests.FieldThatIsNotOneOfTheRequest_IsRefused_AndNamed_BeforeAnyProviderIsCalled` |
| A field that a request does not have is refused by its path, in every endpoint; the API description closes what is sent and never what is answered | `UnreadableRequestTests.Body_ThatCannotBeRead_Answers400_RunsNothing_AndHoldsNoKey`, `OpenApiTests.Document_ClosesWhatIsSent_AndNeverWhatIsAnswered` |
| A problem is whole whatever the client accepts, and carries no internal detail | `ApiEdgeTests.Problem_IsWhole_EvenForAClientThatTakesNoJson`, `StoreDownTests.RequestThatNeedsADependencyOutOfReach_Answers503_WithADetail_AndHowLongToWait` |
| A field that must come and did not, or that is sent twice, is named by its path, in every body of the API | `RequestBodyTests` |
| A body in an alphabet the platform does not know is the mistake of whoever sent it, and the ways to write UTF-8 are one | `UnreadableRequestTests.Body_InAnAlphabetThePlatformDoesNotKnow_IsNoMistakeOfTheServer` |
| Every error of every module, and of the platform, has a title of its own for a person, in English and in Spanish, and no title is of a code that is gone | `ErrorTitleTests`, `ErrorTitlesTests.Api_TellsTheErrorsOfEveryModuleItLoads_AsTheModuleSaysThem`, `LocaleTests.Error_IsTitledInTheBestSupportedLanguage` |
| Every problem carries a detail, in English and for a developer | `ErrorProblemsTests.ProblemOfAStatus_AlwaysCarriesADetail_OfItsOwn`, `UnreadableRequestTests.MethodOrMediaType_TheEndpointDoesNotTake_IsAnsweredWithADetail`, `ApiEdgeTests.StrictPolicy_RejectsTheCallerBeyondItsLimit_With429AndRetryAfter` |
| A dependency out of reach answers 503 with its detail and how long to wait, and the API description declares it on every route | `StoreDownTests.RequestThatNeedsADependencyOutOfReach_Answers503_WithADetail_AndHowLongToWait`, `ApiContractTests.Document_MatchesTheCommittedSnapshot` |
| The OpenAPI document is reviewed as a snapshot, limits included | `ApiContractTests.Document_MatchesTheCommittedSnapshot`, `OpenApiTests.Document_ShowsTheLimitsThatCreateEnforces_AndTypedIdsAsUuids` |
| A closed list of values is published as text and never holds null | `ApiContractTests.Document_ShowsAClosedListOfValues_AsTextThatIsNeverNull` |
| A reference is never flattened into an id and a name | `OpenApiTests.Lint_RejectsSiblingIdAndName_WhereverTheyAreNested`, `OpenApiTests.Document_NeverFlattensAReferenceIntoSiblingIdAndName` |
| Lists return the platform's pages | `HttpTests.EveryEndpoint_ThatReturnsManyItems_ReturnsAPlatformPage` |
| A numbered list shows every row once while nothing changes, and its page and total honor the filter | `NumberedListTests.List_OfRowsThatSortTheSame_ShowsEachOnce_AcrossPages`, `NumberedListTests.Filter_AppliesToThePageAndToItsTotal_AndNobodyElsesRowsCount` |
| Unknown sort fields are refused, and so is a second field on a list that sorts by one | `ListTests.List_WithAnInvalidParameter_Answers400_NamingIt`, `NumberedListTests.List_WithAnInvalidParameter_Answers400_NamingIt`, `PagingTests.Sort_OfAListThatSortsByOneField_RefusesASecond` |
| Idempotency keys: required, one effect, 409 in progress, 422 for another body, and a lease that expires | `IdempotencyTests.WithoutAKey_Answers400_AndHasNoEffect`, `IdempotencyTests.SameKeyTwice_HasOneEffect_AndTheSecondAnswerIsTheFirst`, `IdempotencyTests.SameKey_WhileTheFirstRequestIsInProgress_Answers409Immediately`, `IdempotencyTests.SameKey_WithADifferentBody_Answers422_AndHasNoEffect`, `IdempotencyTests.ExpiredLease_LetsARetryRun_AndTheRequestThatLostItHasNoEffect` |
| Webhooks: one row and one effect, and nothing stored when unsigned | `WebhookTests.RepeatedDelivery_IsAnswered200_AndStoredOnce`, `WebhookTests.UnsignedDelivery_IsAnswered401_AndNeverStored`, `WebhookRelayTests.Webhook_DeliveredManyTimes_HasOneEffect_InTheTenantItNames` |
| Names on the wire are written by hand and reviewed | `FRAPPE1002`, `FRAPPE1003`, `ContractSnapshotTests.Subjects_MatchTheCommittedSnapshot`, `ContractSnapshotTests.Permissions_MatchTheCommittedSnapshot` |

## Security and privacy

| Guarantee | Proof |
| --- | --- |
| Exactly one policy per message, of five kinds | `FRAPPE1001`, `PolicyAttributeTests.PolicyKinds_Always_AreTheClosedSetOfFive` |
| An endpoint never dispatches a `[System]` message | `FRAPPE1010` |
| What the system does is recorded as the system | `JobTests.Run_IsTheSystem_WithTheTickAsItsCause` |
| Another tenant is not found, never forbidden | `EndpointTests.SessionPinnedToAnotherTenant_Answers404_NotForbidden`, `EndpointTests.UnpinnedSession_ThatIsNotAMemberOfTheTenant_Answers404` |
| A `[Public]` global route answers anyone, in the language of the request, and runs in no tenant | `GlobalRouteTests.GlobalRoute_AnswersTheSame_WithoutASession_AndToAnyOne`, `GlobalRouteTests.GlobalRoute_WithACredentialNobodyAccepts_Answers401`, `GlobalRouteTests.GlobalRoute_SpeaksTheLanguageOfTheRequest`, `GlobalRouteTests.GlobalRoute_RunsInNoTenant_EvenForASessionPinnedToOne` |
| A route is global only when its endpoint says so, and a global one that needs a tenant stops the start | `GlobalRouteTests.RouteOfABusiness_IsNotServedWithoutOne`, `GlobalRouteTests.GlobalRoute_DoesNotExistBelowABusiness`, `HttpConventionsTests.EndpointInATenantNobodyChecked_FailsTheStart` |
| The work of a route of no business is inside the one the server finds for it, with its audit, its events and what is encrypted, and stays there when it is tried again | `FoundTenantTests` |
| What a route starts with belongs to one module, which may map several of it: below a business, below `/me` and below none | `RouteOwnerTests`, `HttpConventionsTests.GlobalResource_MappedByTwoModules_FailsTheStart`, `HttpConventionsTests.GlobalResource_WithSeveralRoutesInOneModule_Starts` |
| One module owns the tenants: it answers who they are in place of the platform, and only it maps the collection of them | `TenantOwnerTests`, `RouteOwnerTests.ModuleThatOwnsTheTenants_MapsNothingBelowTheCollection`, `RouteOwnerTests.RouteThatSaysNotWhoseItIs_FailsTheStart` |
| Whoever has to sign in and has no session is told that before anything else that is wrong with their request, in every route, and a route open to anyone still checks its headers | `NoSessionTests`, `FoundTenantTests.WhoeverHasNoAccount_Answers401_AndNothingIsAsked`, `IfMatchTests.WhoeverHasNoSession_IsToldThat_AndNotThatTheirVersionIsMissing`, `WebhookRouteTests` |
| What is the caller's own needs a session and no permission, and nobody reaches anybody else's | `OwnRouteTests.OwnRoute_WithNoSession_Answers401`, `OwnRouteTests.OwnRoute_AnswersEachPersonWithTheirOwn_AndNeedsNoPermission`, `AuthorizationTests.OwnMessage_OfAnybodySignedIn_Runs_WithoutAskingTheAuthorizer`, `AuthorizationTests.OwnMessage_OfNobody_OrOfASessionWithNoAccount_IsUnauthenticated`, `HttpConventionsTests.EndpointOfABusiness_ThatAsksForNoPermission_FailsTheStart` |
| A delicate change needs a proof of the last five minutes, asked only of who may do it, and changes nothing without one | `AuthorizationTests.DelicateMessage_NeedsAProofOfTheLastFiveMinutes`, `AuthorizationTests.DelicateMessage_OfWhoMayNotDoIt_IsForbidden_AndAsksForNoProof`, `OwnRouteTests.DelicateChange_WithAnOldProof_Answers403_WithACodeOfItsOwn_AndChangesNothing`, `IdempotencySettlementTests.AnswerThatAsksForAProof_ReleasesTheKey_SoTheSameRequestGoesThroughAfterIt`, `FRAPPE1018` |
| A business is entered by whoever owns it now and by nobody else; whoever stops owning it is out with the next request, and somebody else is told the same as of one that does not exist | `GetBusinessTests` |
| The request a tenant is born in is answered in its language, as every later one, unless its caller asked for another | `LanguageTests.RunATenantIsBornIn_GoesOnInItsLanguage_ExceptWhatTheCallerAskedFor`, `CreateBusinessTests.BusinessOfAnotherLanguage_IsAnsweredTheSame_WhenItIsCreated_Repeated_AndRead` |
| Whoever may not know a tenant is not answered in its language, with a session or without one | `LocaleTests.CallerOutsideTheTenant_IsNotAnsweredInItsLanguage`, `GetBusinessTests.WhoeverMayNotKnowIt_ReadsTheSameWords_WhetherItExistsOrNot` |
| A tenant may write in a language the system does not speak: its texts are read in it, and an error says the one it is really in | `LocaleTests.TenantOfALanguageTheSystemDoesNotSpeak_IsToldItsErrorsInTheClosestOne`, `GetBusinessTests.WhoeverNamesNoLanguage_ReadsTheOneTheBusinessWritesIn` |
| In a business that is closing or suspended its owners only look, but to leave, to close one that is suspended, to open again one that is closing, and to hide the address of a branch; one that is archived or erased is entered by nobody | `OwnerAuthorizerTests`, `GetBusinessTests.BusinessThatIsNotOpen_IsLookedAt_WhileItCanComeBack`, `BusinessPresenterTests` |
| A failing authorizer denies | `AuthorizationTests.FailingAuthorizer_DeniesInsteadOfAllowing` |
| Development stand-ins refuse to start elsewhere | `HttpConventionsTests.DevelopmentStandIn_OutsideDevelopment_FailsTheStart` |
| No identity provider package | `ForbiddenPackageTests.ForbiddenPackage_IsInNoLockFileOfWhatShips` |
| Encryption and lookup hashes give known answers, and a moved ciphertext does not decrypt | `PersonalDataProtectorTests.Protect_WithAKnownNonce_ProducesTheKnownCiphertext`, `PersonalDataProtectorTests.Unprotect_AtAnotherLocation_Fails`, `PersonalDataProtectorTests.Hash_OfAKnownValue_IsTheKnownHmac` |
| Every personal value is stored only as ciphertext, and follows a key rotation | `PersistenceModelTests.EveryPersonalValueObject_IsStoredOnlyAsCiphertext`, `KeyRotationTests.ValuesOfARetiredKey_AreProtectedWithTheCurrentOne_InEveryTenant_AlsoAClosedOne`, `KeyRotationTests.ValueOfNoTenant_IsProtectedWithTheCurrentKeyToo` |
| A personal value that was loaded is encrypted again only when it changed, and is decrypted again only when it is not exactly what was loaded | `PersonalDataTests.PersonalValue_ThatIsTheOnlyChangeOfWhatWasLoaded_IsStored`, `ModuleSaveInterceptorTests.PersonalValue_IsRememberedWhenItIsLoaded_IfItCanBeSaved`, `ModuleSaveInterceptorTests.PersonalValue_ThatWasOpenedWhenItWasLoaded_IsNotOpenedAgain`, `ModuleSaveInterceptorTests.PersonalValue_ThatIsMovedToAnotherRow_IsNotSaved`, `OpenedValuesTests` |
| A rotation waits for the rows somebody is changing, so no value of an old key is left when it ends well | `KeyRotationTests.ValueOfARowSomebodyIsChanging_IsWaitedFor_AndNotLeftBehind`, `KeyRotationTests.ValueOfARowHeldForLong_FailsTheRun_AndStopsNothingElse` |
| The keys of Data Protection are stored only as ciphertext, follow a key rotation, and one that was stored in the clear is protected by it | `KeyRingTests` |
| Two personal values never share a column | `GlobalTableConventionTests.TwoPersonalValuesOfOneName_AreRefused_InOneTable` |
| Every text of the system is in every language, a variant holds only what differs, and all fill in the same values | `SystemTextTests.EveryLanguage_HasEveryText`, `SystemTextTests.EveryVariant_HoldsOnlyWhatDiffersFromItsLanguage`, `SystemTextTests.EveryTranslation_FillsInTheSameValues` |
| A text is never read in the language of the server, and one that does not exist does not compile | `FRAPPE1019` |
| What somebody typed is only text in the design of a mail, between tags and in an attribute with quotes | `HtmlTests.WhatIsPutInAHole_IsReadAsText` |
| A mail never goes to an address that nobody gets mail at, nor to another one than what was written: letters that are not ASCII are refused before the `@`, and the domain is written in ASCII | `DeliverableAddressTests`, `EmailTests`, `InvitedEmailTests`, `ResendChannelTests.DomainWithAccents_IsWrittenAsItIsLookedUp` |
| One address is one account and one invitation, whichever way its domain is written: `ana@xn--pea-8ma.com` is `ana@peña.com` | `DeliverableAddressTests`, `EmailTests`, `InvitedEmailTests`, `SignInTests.DomainWithAccents_IsOneAccount_WhicheverWayItIsWritten`, `InvitationTests.DomainWithAccents_IsOneAddress_WhicheverWayItIsWritten` |
| The design of a mail is readable where a `style` element is ignored, and its images travel with it | `ResendChannelTests.Design_IsSentReadableWithoutAStyleElement_WithItsImage_NextToTheText` |
| Anyone reads the terms and the privacy policy in force, and any version somebody accepted before; one of the future is seen by nobody | `LegalDocumentTests.PublishedVersion_IsTheOneInForce_AndTheOneBeforeIsStillRead`, `LegalDocumentTests.VersionOfTheFuture_IsSeenByNobody_UntilItsDay` |
| Legal texts are written by whoever runs the platform: the application cannot, a deployment does not touch them, and the database refuses a row nobody could read | `LegalDocumentTests.WhatIsInTheDatabase_IsNeverWrittenByTheApplication_NorOverwrittenByADeployment`, `LegalDocumentTests.RowTheApplicationCouldNotRead_IsRefusedByTheDatabase` |
| A person chooses a language the platform has, or the one of another country where it is spoken, and a tag that only looks like one is refused | `KnownLanguagesTests`, `ProfileTests.LanguageThePlatformDoesNotHave_IsRefused_AndChangesNothing`, `ProfileTests.LanguageOfAnotherCountry_OrOneOnlyBusinessesWriteIn_MayBeChosen` |
| Registering tells nobody whether an address has an account: the answer is the same, and its owner gets a mail | `RegistrationTests.UsedAddress_IsAnsweredTheSame_AndItsOwnerIsToldInTheirLanguage` |
| Whoever registers the address of somebody else first gets nothing: the password is the one of the registration whose code was given | `RegistrationTests.PasswordThatCounts_IsTheOneOfTheRegistrationWhoseCodeWasGiven`, `RegistrationTests.Mail_IsInTheLanguageTheyRegisteredIn_WithTheCodeAndTheButton` |
| Whoever has a link that was sent to their address registers with it and no code, it gives nothing of an account that exists, and it makes one account ever, used many times at once or when its address is free again | `InvitedRegistrationTests`, `LostConnectionTests.InvitedPersonWhoseAnswerIsLost_IsSignedIn` |
| Another module learns who a person is only by asking, ten at most, in one read; whoever cannot be read is left out, and what it is told prints nobody's name | `FacadeTests` |
| Another module learns whether a business works, how to reach it and who owns it only by asking, in one read each, inside that business; what it is told prints no telephone and no address | `FacadeTests.Business_IsToldWhole`, `FacadeTests.BusinessThatStopped_DoesNotWork_AndIsStillRead`, `BusinessStatementTests.Facade_AnswersEachQuestion_WithOneRead` |
| That somebody had an account that was not theirs is known for as long as the account is | `FacadeTests.AccountThatSomebodyTook_IsToldWithWhenItWasTheirs` |
| Nobody waits to be let in because somebody else holds their session | `SessionTests.SessionThatSomebodyHolds_IsUsedMeanwhile_AndWrittenByTheNextRequest` |
| A code of a mail has five tries, however many come at once, each counted once though its answer is lost, and opens one session | `EmailCodeTests.SameTry_IsCountedOnce_AndGoesOnThoughItWasTheLast`, `LostConnectionTests.LastTryWhoseAnswerIsLost_IsCountedOnce_AndOpensTheSession`, `RegistrationTests.ManyWrongCodesAtOnce_GetFiveTries_AndNobodyIsToldToTryAgain`, `RegistrationTests.FiveWrongCodes_SpendIt_AndTheRightOneNoLongerWorks`, `RegistrationTests.Code_IsUsedOnce` |
| An address is sent one code a minute and five an hour | `RegistrationTests.AskingWithinTheMinute_IsTold_HowLongToWait`, `CodeAllowanceTests.Address_HasOneCodeAMinute_AndFiveAnHour_WithoutTheStoreLearningIt` |
| Twenty wrong codes in a row stop the codes of an address for a day, with an account or without one, and never its password | `CodeFailureTests`, `CodeFailuresTests`, `LostConnectionTests.TryWhoseAnswerIsLost_IsCountedOnce_AmongTheWrongOnesOfTheAddress` |
| The Migrator starts with every module, whatever the modules need in the other hosts | `MigratorHostTests` |
| Each unit of work of a run reads what the database holds by then | `ExternalEffectTests.EachUnitOfWork_ReadsWhatTheDatabaseHoldsByThen` |
| What is counted outside the database is counted once, however many attempts a request takes | `SignInWithPasswordTests.RequestThatRunsAgain_CountsOnce_AndGivesTheSameSession`, `LostConnectionTests`, `RetriedRegistrationTests` |
| Signing in tells nobody whether an address has an account, and what fails is answered the same | `SignInTests.WrongPassword_AndAddressWithNoAccount_AreAnsweredTheSame`, `SignInWithPasswordTests.AddressWithNoAccount_IsCheckedToo_AndCountsAsAFailure` |
| Ten failures make that place wait for that address, and never lock the account | `SignInTests.AfterTenFailures_ThatPlaceWaits_EvenWithTheRightPassword`, `SignInTests.GettingItRight_ForgetsTheFailures`, `SignInFailuresTests.Failures_AreCountedByPlace_SoNobodyKeepsSomebodyElseOut` |
| A session that is closed or over stops working on its next request | `SessionTests.SessionThatIsClosed_StopsWorkingOnItsNextRequest`, `SessionTests.SessionThatIsOver_NoLongerWorks_NorIsListed`, `SessionTests.SessionOpenedBeforeTheyAllClosed_NoLongerWorks` |
| A person sees and closes only their own sessions | `SessionTests.SessionOfSomebodyElse_IsNotFound_AndGoesOn`, `SessionTests.ClosingTheOthers_LeavesTheOneThatAsks_AndThoseOfOtherPeople` |
| A password that changes while it is being checked opens no session | `SignInTests.PasswordThatChangesWhileItIsChecked_OpensNothing`, `SignInTests.ChangeThatIsAboutToCommit_IsWaitedFor`, `PasswordChangeTests.SessionBeingOpened_IsOlderThanTheChangeThatWaitsForIt` |
| Asking for another password tells nobody whether an address has an account | `PasswordResetTests.AddressWithNoAccount_IsAnsweredTheSame_AndGetsNoMail` |
| A password that changes ends every session but the one that changed it, and a reset is used once | `PasswordChangeTests.Change_ClosesEveryOtherSession_AndTheOneThatAsksGoesOn`, `PasswordResetTests.PersonWhoGivesTheCode_HasAnotherPassword_AndOnlyTheNewSession`, `PasswordResetTests.Reset_IsUsedOnce_AndTheOlderOnesWithIt`, `PasswordResetTests.TwoResetsOfAnAddress_GivenAtOnce_ChangeThePasswordOnce` |
| A session that ended does not come back, and nobody who holds one keeps the owner from recovering the account | `PasswordChangeTests.SessionThatEndsDuringTheChange_DoesNotComeBack_NorTakesTheAccount`, `PasswordChangeTests.ResetSheAskedFor_SurvivesAChangeMadeFromASession` |
| A session left open changes no password, and is no way to try them | `PasswordChangeTests.SessionLeftOpen_IsNotEnough_UntilTheyProveItIsThem`, `PasswordChangeTests.ProvingAndSigningIn_ShareTheirFailures` |
| Another address counts only after its code, whoever had the previous one is told, and only who asked can confirm it | `EmailChangeTests.NewAddress_CountsOnlyAfterItsCode`, `EmailChangeTests.NewAddressGetsTheCode_AndTheOldOneIsTold`, `EmailChangeTests.ChangeOfSomebodyElse_IsNotFound_EvenWithItsCode` |
| Asking to move an account to an address that another one has is answered as any other, and the owner of that address is told | `EmailChangeTests.AddressOfAnotherAccount_IsAnsweredTheSame_AndItsOwnerIsToldInTheirLanguage`, `EmailChangeCodeComposerTests.OwnerOfATakenAddress_IsTold_WhateverBecameOfTheCode_UntilItExpires` |
| An account whose address was changed is given back for 30 days, by hand and on the server only, and it is written down | `GiveAccountBackTests`, `OperatorCommandHostTests` |
| A change of address asked for before the password changed, or the account was given back, no longer counts | `EmailChangeTests.ChangeAskedForBeforeThePasswordChanged_NoLongerWorks`, `GiveAccountBackTests.ChangeWhoeverTookItLeftPending_DoesNotTakeItAgain` |
| A new version of the terms or the privacy policy is pending until it is accepted, and blocks nothing | `ProfileTests.NewVersion_IsPendingUntilTheyAcceptIt_AndBlocksNothing` |
| What a response says beyond its aggregate changes its `ETag`, and makes no edit stale | `ProfileTests.NewVersionOfADocument_ChangesTheETag_AndNotWhatMayBeEdited` |
| Of two people who give an account back at once, one does | `GiveAccountBackTests.AccountGivenBackTwiceAtOnce_IsGivenBackOnce` |
| What a session asked for is forgotten when every session ends, whatever the clocks of two replicas say | `EmailChangeTests.ChangeAskedForBeforeTheAccountWasRecovered_NoLongerWorks`, `EmailChangeTests.ChangeAskedForAfterAReplicaAheadEndedTheSessions_Works`, `GiveAccountBackTests.ChangeWhoeverTookItLeftPending_DoesNotTakeItAgain` |
| What nobody confirmed is deleted after a day, and what identifies people when it stops being of use | `DeleteOldRequestsTests` |
| Which sessions end does not depend on the clocks of two replicas being the same | `ReplicaClockTests` |
| Other modules hear what happens to an account, by its id and with nothing personal | `AccountEventTests` |
| The database shows no name, no address, no password and no token of a person | `RegistrationTests.NothingThatIdentifiesAPerson_NorOpensTheirAccount_IsReadableInTheDatabase` |
| A leaked password is refused, the service that lists them learns five characters of a hash, and its silence stops nobody | `RegistrationTests.LeakedPassword_IsRefused_AndDoesNotMakeThemWait`, `LeakedPasswordsGatewayTests` |
| Logs never show a personal value | `ContactLoggingTests`, `PersonalDataTests.PersonalValue_NeverShowsItself_AloneNorInsideARecord` |
| Security headers on every response; CORS only for explicit origins, which can read `ETag`, `Location` and `Retry-After` | `ApiEdgeTests.EveryResponse_CarriesTheSecurityHeaders`, `ApiEdgeTests.OriginThatIsNotExplicit_FailsTheStart`, `ApiEdgeTests.Cors_LetsAListedOriginReadTheHeadersAClientActsOn` |
| The strict rate limit of a caller is one window per module, so a module takes nothing from another | `ApiEdgeTests.StrictWindow_IsOnePerModule_SoAModuleTakesNothingFromAnother` |
| Whoever asks for many mails keeps nobody of the same address from signing in and waits less than an hour; only what asks a provider that bills may refuse until the day ends | `RateLimitTests.OriginThatUsedItsBudgetOfTheHour_WaitsLessThanAnHour_AndStillDoesEverythingElse`, `RateLimitPolicyTests` |
| The rate limit of a caller is one for every replica, and each replica counts on its own only while the store they share is out of reach | `RateLimitTests.TwoHostsOnTheSameStore_ReachTheLimitTogether`, `RateLimitTests.StoreOutOfReach_EachHostCountsOnItsOwn_AndSaysSo`, `SharedWindowTests.TwoReplicas_ReachTheLimitTogether`, `SharedWindowTests.StoreOutOfReach_AnswersNothing_AndFailsNothing`, `SharedWindowTests.StoreThatHangs_IsNotAskedAgain_ForAMoment`, `SharedWindowLimiterTests.WhatAReplicaCountedOnItsOwn_IsKept_WhileItStillCounts` |
| Where a request comes from is what a trusted proxy forwards and nothing anyone else writes, and a proxy nobody can read stops the start | `RateLimitTests.RequestThroughATrustedProxy_IsCountedByTheAddressItForwards`, `RateLimitTests.ForwardedAddress_FromAConnectionNobodyTrusts_IsIgnored`, `RateLimitTests.AddressTheCallerPutBeforeTheProxys_IsNotBelieved`, `RateLimitTests.SchemeTheProxyEnded_IsBelieved_OnlyFromATrustedOne`, `RateLimitTests.TrustedProxyNobodyCanRead_StopsTheStart_AndIsNamed` |
| A caller has one window whatever business it names, with a session or with none, and a credential nobody accepts is counted by where it comes from | `RateLimitTests.CallerWithNoSession_HasOneWindow_WhateverBusinessItNames`, `RateLimitTests.CallerWithASession_HasOneWindow_WhateverBusinessItNames_AndIsNotAnotherUser`, `RateLimitTests.CredentialNobodyAccepts_IsCountedByItsOrigin_AndThenRefused` |
| The addresses of one /64 of IPv6 are one origin, so a caller that changes address keeps its window | `RateLimitTests.AddressesOfOneOrigin_ShareAWindow` |
| No stretch as long as a sliding window lets more than its limit through, a refusal says how long is really left, and a budget of the day ends with the day | `SharedWindowTests.WindowThatSlides_LetsNoMoreThanItsLimitThrough_InAnyMinute`, `SharedWindowTests.WindowsOfOneName_AreTakenTogether_OrNotAtAll`, `RateLimitTests.OriginThatUsedItsBudgetOfTheDay_IsToldToWaitForTheDay_HoweverOftenItAsks`, `SharedWindowTests.Refusal_SaysHowLongIsReallyLeft`, `RateLimitTests.Refusal_SaysHowLongIsReallyLeft_AndWhoWaitsThatLongIsAnswered`, `RateLimitTests.OriginThatUsedItsBudgetOfTheDay_IsRefusedUntilTheDayEnds_WhileAnotherIsAnswered` |
| What is counted for a caller is never kept under its address or its name | `SharedWindowTests.Name_IsNeverKeptAsItIsWritten` |
| Local secrets are never versioned | `eng/scripts/check-env-ignored.sh` |

## Observability and resilience

| Guarantee | Proof |
| --- | --- |
| Logging is source-generated, and Application never logs | `CA1848`, `ModuleShapeTests.DomainApplicationAndContracts_ReferenceNoPackageAndNoSharedFramework` |
| Metric labels are bounded | `FRAPPE1004` |
| Business metrics count only what committed | `MetricTests.ChangeThatIsSavedButNotCommitted_IsNotCounted`, `MetricTests.FailedHandler_IsNotCounted` |
| A request that fails to be saved, or whose session ended meanwhile, is not measured as a wrong password or a refused code, so the alert on wrong passwords does not take it for somebody trying them | `OutcomeMetricTests`, `OutcomeTests` |
| Every `HttpClient` has a resilience handler | `HttpClientTests.EveryRegisteredHttpClient_HasAResilienceHandler` |
| A required dependency with no registration fails the start | `RequiredDependenciesTests.MessageRequiringAPortNobodyRegistered_FailsTheStart_NamingBoth` |
| Each criticality has its effect on readiness | `ReadinessTests` |
| An optional dependency that does not answer is given up after a second, and readiness stays healthy | `DependencyModelTests.OptionalDependencyThatHangs_IsGivenUpSoon_AndReadinessStaysHealthy` |
| A dependency that does not answer makes a container unhealthy only when it is critical: no check takes as long as the probe of the container waits | `HealthProbeTests` |
| Alert rules are reviewed, and fire only when they should | `ContractSnapshotTests.AlertRules_MatchTheCommittedSnapshot`, `AlertRuleTests` |
| A module declares its own alerts, each named after it, and no two alerts of the platform or of a module share a name | `ModuleAlertTests`, `ModuleAlertTests.AlertNamedAsAnother_OfAModuleOrOfThePlatform_IsRefused` |
| An alert on a counter tells its first failure and what failed while nobody read the metrics, and takes nothing old for new after such a pause | `AlertRuleTests` |
| Every metric an alert reads is one the code makes | `AlertMetricTests.EveryMetricAnAlertReads_IsOneTheCodeMakes` |
| A trace crosses from the sender to the consumer | `HostRoleTests.Worker_ConsumesAMessage_InTheTraceOfWhateverSentIt` |

## Branches

| Guarantee | Proof |
| --- | --- |
| A business never has more branches than it may, however many people create at once | `BranchTests.ManyCreationsAtOnce_NeverPassTheMaximum` |
| Two branches that are not closed for good never share a name, whatever its case and accents, and one that is leaves it free | `BranchTests.NameOfAnother_IsTaken_WhateverItsCaseAndAccents`, `BranchTests.ClosedForGood_FreesItsName_AndDoesNotCount` |
| A double click makes one branch | `BranchTests.SameRequestAgain_IsAnsweredTheSame_AndMakesOne` |
| Nobody reads, changes nor deletes a branch of another business, and it is answered as one that never was | `BranchAccessTests` |
| Reading a list of branches asks the database the same as reading one, and never fails because somebody is deleting one of them | `BranchStatementTests.Reading_AsksTheSame_ForOneAndForAList`, `BranchTests.ListWhileBranchesComeAndGo_NeverFails` |
| The database refuses a branch in service that serves in no way, a closing without a reason and a limit out of its range | `BranchConstraintTests` |
| A branch that worked once is never deleted | `BranchTests.BranchThatWorkedOnce_IsNotDeleted` |
| A branch copied from another takes how that one works, and never its name, its address, its contact, its dates nor its history; one of another business is not copied | `CopyTests` |
| What a branch tells of itself is translated by itself, what a person translated is not replaced, and whoever translates is not told whose it is | `DescriptionTests` |
| Every owner is told, in their language, that a branch was closed, that it has a last day or that it moved, and no mail says its address nor why it was closed | `BranchMailTests` |
| A mail tells what somebody decided while it is still so, and never in the name of one what another decided later | `BranchClosedComposerTests` |
| Every owner is told once that the last day of a branch ended, and nobody who opened it again meanwhile | `SettleBranchesTests.EndOfTheLastDay_IsToldToEveryOwner_Once`, `BranchClosedComposerTests.EndOfTheLastDay_IsTold_UnlessItWasOpenedAgain` |
| The address of a branch is kept encrypted, and neither the audit nor a log says it | `PlaceTests.FirstAddress_IsKeptEncrypted_AndNoLongerMissing`, `PlaceTests.AuditOfAnAddress_SaysThatItChanged_AndNotWhatItWas`, `AddressTests.WhereSomebodyMayLive_NeverAppearsInALog` |
| A point that is more than 30 kilometres away from its city is told with the distance, and kept when somebody confirms it | `PlaceTests.PointFarFromTheCity_IsToldWithItsDistance_AndKeptWhenItIsConfirmed` |
| A hidden address is shown by one act alone, which asks for the password | `PlaceTests.HiddenAddress_IsPublishedWithThePassword_AndHiddenWithoutIt`, `AddressTests.HiddenAddress_IsShownByOneActAlone` |
| A branch that moves to another time zone keeps the one it had for the days it already worked | `PlaceTests.BranchInService_MovesWithThePassword_AndItsZoneChangesTheNextDay`, `PlaceTests.BranchThatIsBackInPreparation_KeepsTheZoneOfTheDaysItWorked` |
| The point of an address is corrected without the password only near where it was put, and many small corrections never add up to a move | `AddressTests.ManySmallCorrections_NeverAddUpToAMove`, `PlaceTests.PointOfABranch_IsCorrectedWithoutThePassword_AndNotTakenFar`, `BranchMailTests.PointThatIsCorrected_IsToldToNobody` |
| A branch in service is never left without a contact by whoever edits it | `PlaceTests.LastContactOfABranchInService_IsNotTakenAway_ButByItsBusiness`, `BranchProfileTests.ContactTakenAway_WhileTheBranchIsPutInService_WaitsItsTurn` |
| What a branch tells of itself is never changed after it was closed for good, also by whoever began before | `BranchProfileTests.BranchClosedForGood_WhileItsProfileIsEdited_WaitsItsTurn`, `BranchProfileTests.ProfileOfABranchClosedForGood_IsNotEdited` |
| The migration that gave each branch its profile loses nothing but what could not be read in another table | `ProfileMigrationTests` |
| Whoever changes what a branch tells of itself, a machine that translates it included, never stops whoever changes what it is | `BranchProfileTests.ProfileAndBranch_ChangeAtOnce_AndNeitherIsStaleForTheOther`, `BranchProfileTests.TranslationOfAMachine_DoesNotStopWhoeverEditsTheBranch` |
| Hiding an address never fails because somebody is editing the branch | `PlaceTests.HidingAnAddress_NeverFails_BecauseSomebodyEditsTheBranch` |
| An owner may hide an address also while the business is closing or suspended | `AlwaysAllowedTests`, `OwnerAuthorizerTests.Owner_DoesEverythingWhileItIsOpen_AndLooksWhileItCanComeBack` |
| The name of a group of tags is written once, every tag is of a group there is, and one that left the file still names its tags | `BranchOptionsTests.GroupThatLeftTheFile_IsRetired_AndStillNamesItsTags`, `BranchOptionsTests.Tag_IsAlwaysOfAGroupThereIs`, `TagGroupMigrationTests` |
| A branch has each tag once, in the order it was said, and PostgreSQL refuses one that is in no catalogue, two in one place and one of another business; the migration that gave them a table loses none | `BranchProfileTests.Tags_AreReadInTheOrderTheyWereSaidLast`, `BranchProfileTests.TagThatCannotBe_IsRefusedByPostgreSQL`, `TagMigrationTests` |
| Every type, tag, moment and reason is written in the languages of the platform, and loading them again changes nothing | `BranchOptionsTests` |

## Hours of a branch

| Guarantee | Proof |
| --- | --- |
| A branch is put in service only when it lacks nothing, also when its hours are taken away at the same moment | `LifeTests.Branch_IsPutInService_OnceItLacksNothing`, `LifeTests.LaunchWhileItsHoursAreTakenAway_NeverLeavesItWorkingWithNone` |
| Closing for good asks for the password and for a reason, and its last day is served whole and is final once it passed | `LifeTests.BranchIsClosed_WithThePassword_AndAReasonToCloseForGood`, `LifeTests.LastDay_IsServedWhole_AndFinalOnceItPassed`, `LifeTests.BranchWhoseLastDayPassed_IsClosedForGood_AndThatIsFinal`, `LastDayPassedTests` |
| A branch whose last day ended leaves its name and its place at once, to one that is created, renamed or opened again | `LastDayPassedTests.BranchWhoseLastDayEnded_LeavesItsNameAndItsPlace_ToANewOne`, `LastDayPassedTests.BranchWhoseLastDayEnded_LeavesItsName_ToOneThatIsRenamed`, `LastDayPassedTests.BranchWhoseLastDayEnded_LeavesItsName_ToOneThatIsReopened`, `LastDayPassedTests.BranchWhoseLastDayEnded_LeavesItsPlace_ToOneThatIsReopened`, `LastDayPassedTests.BranchWhoseLastDayEnded_LeavesItsName_HoweverManyEndedBeforeIt`, `LockOrderTests.NameOfABranchThatEnded_IsWaitedFor_WhileSomebodyHoldsIt` |
| Other modules never take for open a branch whose last day ended | `FacadeTests.BranchWhoseLastDayEnded_IsNotInService_ThoughNobodyWroteItDown` |
| A food truck that stays open longer is at the stop that was made longer | `DayEdgesTests.OpeningThatMakesAStopLonger_IsAtThatStop` |
| Opening branches again and creating new ones at once never pass the maximum | `LifeTests.ReopeningAndCreatingAtOnce_NeverPassTheMaximum` |
| Other modules hear all of a branch that works, nothing of one in preparation, and never its address nor its contact | `LifeTests.WhatOthersHear_IsWhole_AndHasNothingPersonal`, `LifeTests.WhatChangesOfABranchThatWorks_IsTold_AndOfOneInPreparationIsNot`, `BranchProfileTests.EachField_ThatChanges_IsTold_OfABranchThatWorks_AndOfNoOther` |
| A date replaces the whole day, from today on, and one with hours says those of every way of serving that has its own | `DateTests.Date_ReplacesTheWholeDay_AndIsTakenAway`, `DateTests.DateWithHours_SaysTheOnesOfEveryWayOfServingThatHasItsOwn`, `DatesAndPausesTests.Date_IsLoadedFromTodayOn_AndNotTooFar` |
| A pause always ends by itself with the day of work at the latest, a double click makes one, and ending an old one never ends a newer | `DatesAndPausesTests.Change_EndsAfterNow_AndWithTheDayOfWorkAtTheLatest`, `DateTests.Pause_IsMadeOnce_AndEndsByItsId`, `DatesAndPausesTests.EndingAnOldChange_LeavesTheNewerOne`, `DateTests.ManyPausesAtOnce_LeaveOneInForce` |
| Two periods never hold the same day, and one that replaces another takes only its days | `PeriodsTests.TwoPeriods_NeverHoldTheSameDay`, `PeriodsTests.PeriodThatReplaces_TakesItsDays_AndLeavesTheOthers` |
| The days of a period that passed stay as they were, whoever moves it or takes it away | `PeriodsTests.PeriodThatBegan_IsNotMovedAhead`, `PeriodsTests.PeriodThatBegan_KeepsItsFirstDay_AndMayEndAnotherDay` |
| What is told of a schedule is of the moment its row is held, and not of when somebody asked for it | `SameMomentTests` |
| What is loaded for several branches tells what happened in each, stops nobody else, and says the same of one that is not there and of one of somebody else | `PeriodTests.DateOfAGroup_IsLoadedWhereItCanBe_AndTellsWhatHappenedInEach`, `PeriodTests.PeriodOfAGroup_IsOfEachBranch_WithAnIdOfItsOwn` |
| What is loaded for several branches is kept by each one, and what others hear of it is what it has | `PeriodTests.WhatIsLoadedForSeveral_IsKeptByEachOne`, `ScheduleTests.WhatIsLoadedForSeveral_IsOfEachOne` |
| Two groups at once never wait for each other for ever | `PeriodTests.GroupsAtOnce_NeverBlockEachOther` |
| The next hours count from their day on, though nobody touches the schedule then | `PeriodsTests.NextHours_AreTheNormalOnes_FromTheirDayOn`, `PeriodsTests.NextHours_AreTheNormalOnes_ForWhatIsToldAndForWhatABranchNeeds`, `NextHoursTests` |
| A branch whose last day ended is written down as closed once, since the instant it ended, and leaves its name | `SettleBranchesTests` |
| Until it is written down, it is listed as closed, and whoever creates a branch finds its name and its place free | `LastDayPassedTests` |
| The last day of a branch ends at the same instant in every reading, also when the clocks skip that hour or repeat it | `EndOfTheLastDayTests` |
| A branch in service never loses its last hours, and one closed for good is only looked at | `HoursTests.BranchInService_IsNotLeftWithNoHours_AndOneClosedForGoodIsNotTouched`, `PeriodsTests.OnlyHoursOfABranchInService_AreNotTakenBack`, `BranchTests.BranchClosedForGood_IsOnlyLookedAt_AndMayBeHidden` |
| Whoever changes the hours never stops whoever changes the rest of a branch, and two who change the hours at once do not lose any | `HoursTests.HoursAndData_HaveVersionsApart`, `HoursTests.ManyWhoChangeTheSameHoursAtOnce_AreNotAllHeard` |
| Another end of the day counts from the next day of work, and never cuts what is loaded | `ScheduleTests.AnotherEndOfTheDay_CountsFromTheNextOne_AndMayBeTakenBack`, `HoursTests.EndOfTheDay_CountsFromTheNextOne_AndIsRefusedWhenItCutsAShift` |
| Pausing everything stops also what was opened on its own before | `OpeningTests.PauseOfEverything_StopsWhatWasOpenedOnItsOwnBefore_AndComesBackToIt` |
| An opening no longer than the last order takes orders until it closes | `OpeningTests.OpeningNoLongerThanTheLastOrder_TakesOrdersUntilItCloses`, `ShortOpeningTests` |
| Whether a branch is open follows from what was loaded and from the instant, and the most precise layer decides: the business, its life, what was changed now, a date, a period, the week | `OpeningTests` |
| What was opened outside the hours goes on when a pause over it ends, and an opening of a food truck ends with the stop it made longer | `PauseOverAnOpeningTests`, `StopChangedWhileThereTests` |
| A food truck is never in two places at once, however many people load its stops, and is never open without one | `StopTests` |
| The place of a stop is kept encrypted, and neither the audit nor another module is told it | `StopTests.PlaceOfAStop_IsKeptEncrypted_AndNobodyElseHearsIt`, `StopTests.WhatOthersHear_OfAStop_IsItsHoursAndItsCity` |
| A branch that becomes a food truck, or stops being one, is the same branch, loses no stop without being told, and never shows its new address by itself | `ConversionTests` |
| What a branch loses when it is converted is told before, and a conversion asks for the recent proof and is told to the owners as a move | `ConversionTests.BranchWithAPlace_IsToldWhatItLoses_BeforeItGoesOnTheRoad`, `ConversionTests.Conversion_AsksForTheRecentProof`, `BranchMailTests.ConversionThatEndsSomewhere_IsToldAsAMove` |
| A period or a weekly stop that began changes from now on, and the days that passed stay as they were | `ScheduleTests.PeriodThatBegan_ChangesFromTodayOn`, `StopOverTodayTests`, `StopTests.StopThatIsToday_AndGoesAtAnHourThatPassed_ChangesFromTomorrow` |
| Breakfast, lunch and the rest are inside the hours of the branch, are cut to the ones of a date, and never open nor close anything | `MomentTests` |
| A business is asked once for each holiday, and reminded once of the branches that said nothing; however many answer at once, none is lost | `HolidayQuestionTests`, `HolidayTests.ManyWhoAnswerAtOnce_AreAllHeard` |
| A branch is asked for the holidays that are near as soon as it works, moves, or opens a day that something else closed; a day it closed for one of another city stays closed and is marked | `CityHolidayTests`, `RelaunchedNearAHolidayTests`, `FreedDayTests` |
| No answer to a holiday writes over what somebody loaded that day unless it says so | `HolidayDatesTests.Answer_TakesThePlaceOfWhatSomebodyLoaded_OnlyWhenItSaysSo`, `HolidayEdgeTests.Answer_WhereSomebodyLoadedTheDay_IsToldApart` |
| Nobody is told that a holiday moved when its day was not looked at or its calendar is not loaded, and one that came back takes the mark away | `KeptHolidaysTests.Holiday_IsJudged_OnlyWhereItsDayWasLookedAt`, `HolidayEdgeTests`, `UnknownCalendarTests` |
| The holidays of a business cost the same for one city or for many | `BranchStatementTests.Holidays_AskTheSame_ForOneCityOrForMany`, `HolidayJobTests.HolidaysOfManyPlaces_ComeAtOnce` |
| A holiday changes no hours by itself, also when it moves: somebody answers, and what was loaded for the old day is marked | `HolidayDatesTests`, `HolidayTests.HolidayThatMoves_ChangesNoHours_AndIsAskedAgain` |
| The place of a stop is hidden wherever it is written and nothing refuses it; showing it again asks for the recent proof | `HiddenStopTests`, `StopOfTonightTests`, `StopTests.PlaceOfAStop_IsShownWithTheRecentProof_AndHiddenWithout`, `StopTests.PlaceOfAStop_IsHidden_AndToldToWhoeverHeardOfIt`, `StopOverTodayTests.PlaceOfTonight_IsHidden_AfterItsStreetWasCorrected`, `AlwaysAllowedTests` |
| Two who change the same branch at once take turns, and none holds what the other waits for | `LockOrderTests` |
| The last thing that somebody did with the day of a holiday counts, whether it was an answer or the day itself | `HolidayDatesTests.Answer_Stands_UntilItsDayIsChangedByHand`, `HolidayTests.AnswerWhoseDayIsTakenAway_NoLongerCounts_AndItIsAskedAgain`, `HolidayTests.AsUsual_DoesNotComeBack_WhenTheDayIsLoadedAndDeleted`, `HolidayEdgeTests.AsUsual_DoesNotComeBack_WhenAnotherHolidayOfThatDayWasAnswered`, `HolidayTests.AnswerWhoseDayIsChangedByHand_IsToldToCountNoMore` |
| What a branch needs is told once while it goes on, and telling it changes nothing of the branch | `BranchAttentionTests`, `AttentionTests` |
| Whoever starts to follow the branches reads the ones in service by pages, with the versions that their events carry, and never one of another business | `FacadeTests.List_BringsTheOnesInService_ByPages_WithEveryVersion`, `FacadeTests.BranchesOfAnotherBusiness_AreNotRead` |
| Whether a branch is open is worked out in one place, with everything counted, for the owners and for other modules | `FacadeTests.Opening_CountsEverything` |
| Support sees what has a branch closed and never where somebody lives nor how to call them, and the audit of the business says that it looked | `SupportTests` |
| Every instant is of one day of work and of one only, also when the clocks change or the day ends at another hour, and the change that is said is the first one | `OpeningPropertyTests`, `OpeningClockTests` |
| What passes the end of the day of work is refused with a way to write it that would be taken, and an end that would cut something still to come names it | `TimetableTests.SaturdayFromMidnightToThree_IsRefused_AndSaysToWriteItOnFriday`, `TimetableTests.DayEndThatCutsWhatIsLoaded_IsRefused_AndNamesEachOne`, `TimetableRefusalTests` |
| A food truck is never open without a stop | `OpeningTests.FoodTruck_StaysLongerAtItsStop_AndOpensNowhereWithoutOne`, `OpeningTests.ExtraOpeningOfAFoodTruck_OnlyMakesAStopLonger`, `OpeningTests.FoodTruck_IsOnlyClosedByADateOrAPeriod` |

## Conventions of the code

| Guarantee | Proof |
| --- | --- |
| A command carries only valid values | `FRAPPE1011` |
| Presentation never touches an entity | `ModuleShapeTests.Presentation_NeverTouchesAnEntityOrAnAggregate` |
| No empty ids, and `FromStorage` only where storage is read | `FRAPPE1012`, `FRAPPE1013` |
| Ids are typed | `ModuleShapeTests.Ids_AreTyped_OnEntitiesAndInEverythingAHandlerReceives` |
| Presentation folders match Application's | `ModuleShapeTests.EveryPresentationUseCase_HasItsApplicationFolder` |
| A facade only reads | `FRAPPE1014`, `FacadeTests` |

## Repository and delivery

| Guarantee | Proof |
| --- | --- |
| Every gate passes a good input and fails a bad one | `eng/scripts/tests/run.sh` |
| The root holds only what is allowed | `eng/scripts/check-root-allowlist.sh` |
| Titles, scopes, descriptions and attribution are checked | `eng/scripts/commitlint.sh`, `eng/scripts/check-description.py`, `eng/scripts/check-ai-attribution.sh` |
| Production mirrors the local environment | `eng/scripts/check-compose.py` |
| A generated module, with every kind of artifact, builds and passes its tests | `eng/scripts/check-scaffold.sh` |
| A generator overwrites nothing, and writes everything or nothing | `ModuleGeneratorTests.ModuleThatExists_IsNeverOverwritten`, `ModuleGeneratorTests.FileThatExists_IsNeverOverwritten_AndNothingElseIsWritten` |
| Every recipe, command and file the documentation names exists | `DocumentationTests` |
| No vault package | `ForbiddenPackageTests.ForbiddenPackage_IsInNoLockFileOfWhatShips` |
| Every options class has a validator, and a host names the setting it misses | `HostTests.EveryOptionsClass_HasAValidator`, `HostRoleTests.Api_WithoutARequiredSetting_RefusesToStart_AndNamesIt` |
| Every module that links to the console reads one address, and no host starts with one the mails could not use | `ConsoleOptionsTests` |
| OpenFeature, HybridCache and FusionCache stay in their adapters | `AdapterTests.Library_IsReferencedOnlyByItsAdapter` |
| Each capability works in a module | `CacheTests`, `FeatureFlagTests`, `PhotoTests`, `NotificationTests`, `LocaleTests` |

## Changes and releases

| Guarantee | Proof |
| --- | --- |
| A breaking change of an endpoint, a message, a subject or a permission stops the pull request | `eng/scripts/contract-changes.py`, `ContractComparerTests` |
| Every shipped module is in the API document that is compared | `ApiContractTests.Document_MatchesTheCommittedSnapshot` |
| The name of every metric is reviewed, with the labels of the ones of a domain event and the kind and the unit of any other, and their changes are in the digest | `ContractSnapshotTests.Metrics_MatchTheCommittedSnapshot` |
| Every change of a model has its migration | `PersistenceModelTests.EveryModelChange_HasItsMigration` |
| A migration neither breaks the running version nor locks a table | `eng/scripts/check-migrations.sh`, `MigratorTests.MigrationThatCannotGetItsLock_GivesUpInsteadOfBlockingTheTable` |
| A change runs the integration tests of everything it can reach | `eng/scripts/affected-tests.py` |
| The unit tests notice a change of the code | `eng/scripts/mutation.py` |
| A test is never retried, and a quarantine needs an open issue | `eng/BannedSymbols.Tests.txt`, `eng/scripts/check-quarantine.py` |
| No vulnerable package, no license outside the allowlist | `eng/Directory.Build.props`, `eng/scripts/check-licenses.py` |
| No secret in the history | `eng/scripts/check-secrets.sh` |
| No image runs as root or has a fixable vulnerability | `eng/scripts/check-images.sh` |
| The containers start and answer | `eng/scripts/smoke-test.py` |

## Seen by a person

- `just up` and `just up-all` from a clean clone.
- A trace from end to end in Grafana (<http://localhost:3000>) after `just up-all`.

## Not proven yet

Nothing holds these until the repository lives on GitHub:

- A pull request that goes through every workflow, the merge queue and a release.
- The images published to the registry, with their SBOM and provenance.
