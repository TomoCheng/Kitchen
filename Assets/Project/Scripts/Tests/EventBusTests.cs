using System;
using System.Collections.Generic;
using System.Reflection;
using Kitchen.Core.Data;
using Kitchen.Core.Events;
using Kitchen.Core.Fridge;
using NUnit.Framework;

namespace Kitchen.Core.Tests
{
	// 注意：EventBus 會 catch 訂閱者拋出的例外（含 NUnit 的 AssertionException），
	// 因此訂閱回呼內只記錄資料，斷言一律寫在 Publish 之後。
	public class EventBusTests
	{
		// 技術文件 3.2 v1.0 的 M1 子集（9 條已接線）+ 待 M2/M3 對齊（8 條）= 17 條頻道。
		private const int ExpectedChannelCount = 17;

		[SetUp]
		public void SetUp()
		{
			EventBus.ResetAll();
		}

		[TearDown]
		public void TearDown()
		{
			EventBus.ResetAll();
		}

		// ---- helpers ----

		private static List<T> Capture<T>(EventChannel<T> channel)
		{
			var received = new List<T>();
			channel.Subscribe(received.Add);
			return received;
		}

		private static List<string> CaptureErrors()
		{
			var errors = new List<string>();
			EventBus.ErrorReporter = errors.Add;
			return errors;
		}

		private static DishRecord MakeRecord()
		{
			return new DishRecord("tomato_egg_stirfry", DishRoutes.Sour, "S", 4,
				new DishAffix("sour_ingredient_bonus", 0.124f), "Chef_Lin", 1782541920L, 0.93f);
		}

		/// <summary>IngredientGenerated 的 payload 是 FridgeProduction；此 helper 產一個帶指定食材 id 的產出。</summary>
		private static FridgeProduction Prod(string ingredientId) => new FridgeProduction(FridgeLineKind.Normal, 0, ingredientId);

		private static IEnumerable<FieldInfo> ChannelFields()
		{
			foreach (FieldInfo field in typeof(EventBus).GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))
			{
				if (typeof(EventChannelBase).IsAssignableFrom(field.FieldType)) yield return field;
			}
		}

		private static void Noop<T>(T _)
		{
		}

		/// <summary>以反射替任意頻道加一個空訂閱者（泛型或無參數版皆可）。</summary>
		private static void SubscribeNoop(EventChannelBase channel)
		{
			Type type = channel.GetType();
			Delegate handler;
			if (type == typeof(EventChannel))
			{
				handler = (Action)(() => { });
			}
			else
			{
				Type payloadType = type.GetGenericArguments()[0];
				MethodInfo noop = typeof(EventBusTests)
					.GetMethod(nameof(Noop), BindingFlags.NonPublic | BindingFlags.Static)
					.MakeGenericMethod(payloadType);
				handler = Delegate.CreateDelegate(typeof(Action<>).MakeGenericType(payloadType), noop);
			}
			type.GetMethod("Subscribe").Invoke(channel, new object[] { handler });
		}

		// ---- 每個頻道發布/接收 ----

		// --- M1 子集 ---

		[Test]
		public void InputTapped_Publish_InvokesSubscriber()
		{
			int calls = 0;
			EventBus.InputTapped.Subscribe(() => calls++);

			EventBus.InputTapped.Publish();

			Assert.AreEqual(1, calls);
		}

		[Test]
		public void FridgeSlotChanged_Publish_DeliversPayload()
		{
			var received = Capture(EventBus.FridgeSlotChanged);

			EventBus.FridgeSlotChanged.Publish(new FridgeSlotChangedPayload(2, "tomato", FridgeSlotChangeReason.Produced));
			EventBus.FridgeSlotChanged.Publish(new FridgeSlotChangedPayload(2, null, FridgeSlotChangeReason.Taken));

			Assert.AreEqual(2, received.Count);
			Assert.AreEqual(2, received[0].SlotIndex);
			Assert.AreEqual("tomato", received[0].IngredientId);
			Assert.AreEqual(FridgeSlotChangeReason.Produced, received[0].Reason);
			Assert.IsNull(received[1].IngredientId, "null ingredientId = 空格。");
			Assert.AreEqual(FridgeSlotChangeReason.Taken, received[1].Reason);
		}

		[Test]
		public void IngredientGenerated_Publish_DeliversFridgeProduction()
		{
			var received = Capture(EventBus.IngredientGenerated);
			var production = new FridgeProduction(FridgeLineKind.Category, 3, "onion");

			EventBus.IngredientGenerated.Publish(production);

			Assert.AreEqual(1, received.Count);
			Assert.AreEqual(production, received[0]);
			Assert.AreEqual(FridgeLineKind.Category, received[0].Line);
			Assert.AreEqual(3, received[0].SlotIndex);
			Assert.AreEqual("onion", received[0].IngredientId);
		}

		[Test]
		public void FridgeLineStateChanged_Publish_DeliversPayload()
		{
			var received = Capture(EventBus.FridgeLineStateChanged);

			EventBus.FridgeLineStateChanged.Publish(new FridgeLineStateChangedPayload(FridgeLineKind.Normal, FridgeLineStatus.Counting, 0));
			EventBus.FridgeLineStateChanged.Publish(new FridgeLineStateChangedPayload(FridgeLineKind.Category, FridgeLineStatus.Full, FridgeLineStateChangedPayload.NoCountdownSlot));

			Assert.AreEqual(2, received.Count);
			Assert.AreEqual(FridgeLineKind.Normal, received[0].Line);
			Assert.AreEqual(FridgeLineStatus.Counting, received[0].Status);
			Assert.AreEqual(0, received[0].CountdownSlotIndex);
			Assert.AreEqual(FridgeLineStatus.Full, received[1].Status);
			Assert.AreEqual(-1, received[1].CountdownSlotIndex);
		}

		[Test]
		public void IngredientTaken_Publish_DeliversPayload()
		{
			var received = Capture(EventBus.IngredientTaken);

			EventBus.IngredientTaken.Publish(new IngredientTakenPayload(IngredientTakenSource.FridgeSlot, 1, "egg", IngredientTaker.Manual));
			EventBus.IngredientTaken.Publish(new IngredientTakenPayload(IngredientTakenSource.Plate, IngredientTakenPayload.NoSlot, "lemon", IngredientTaker.Order));

			Assert.AreEqual(2, received.Count);
			Assert.AreEqual(IngredientTakenSource.FridgeSlot, received[0].Source);
			Assert.AreEqual(1, received[0].SlotIndex);
			Assert.AreEqual("egg", received[0].IngredientId);
			Assert.AreEqual(IngredientTaker.Manual, received[0].Taker);
			Assert.AreEqual(IngredientTakenSource.Plate, received[1].Source);
			Assert.AreEqual(-1, received[1].SlotIndex);
			Assert.AreEqual(IngredientTaker.Order, received[1].Taker);
		}

		[Test]
		public void PotAreaModeChanged_Publish_DeliversEveryMode()
		{
			var received = Capture(EventBus.PotAreaModeChanged);
			var modes = (PotAreaMode[])Enum.GetValues(typeof(PotAreaMode));

			foreach (PotAreaMode mode in modes)
			{
				EventBus.PotAreaModeChanged.Publish(mode);
			}

			CollectionAssert.AreEqual(modes, received);
		}

		[Test]
		public void PrepAreaChanged_Publish_DeliversPayload()
		{
			var received = Capture(EventBus.PrepAreaChanged);

			EventBus.PrepAreaChanged.Publish(new PrepAreaChangedPayload(new[] { "egg", "lemon" }));
			EventBus.PrepAreaChanged.Publish(new PrepAreaChangedPayload(new string[0]));

			Assert.AreEqual(2, received.Count);
			CollectionAssert.AreEqual(new[] { "egg", "lemon" }, received[0].PlateContents);
			Assert.AreEqual(0, received[1].PlateContents.Count, "空碟子 = 空清單。");
		}

		[Test]
		public void IngredientDiscarded_Publish_DeliversPayload()
		{
			var received = Capture(EventBus.IngredientDiscarded);

			EventBus.IngredientDiscarded.Publish(new IngredientDiscardedPayload("tomato", IngredientDiscardSource.Pot, 3));

			Assert.AreEqual(1, received.Count);
			Assert.AreEqual("tomato", received[0].IngredientId);
			Assert.AreEqual(IngredientDiscardSource.Pot, received[0].Source);
			Assert.AreEqual(3, received[0].Compensation);
		}

		[Test]
		public void EarlyCookRequested_Publish_InvokesSubscriber()
		{
			int calls = 0;
			EventBus.EarlyCookRequested.Subscribe(() => calls++);

			EventBus.EarlyCookRequested.Publish();

			Assert.AreEqual(1, calls);
		}

		// --- 待 M2/M3 對齊（仍須可發布/接收）---

		[Test]
		public void GoldChanged_Publish_DeliversPayload()
		{
			var received = Capture(EventBus.GoldChanged);

			EventBus.GoldChanged.Publish(new GoldChangedPayload(480, -20));

			Assert.AreEqual(1, received.Count);
			Assert.AreEqual(480L, received[0].NewValue);
			Assert.AreEqual(-20L, received[0].Delta);
		}

		[Test]
		public void OrderConfirmed_Publish_DeliversPayload()
		{
			var received = Capture(EventBus.OrderConfirmed);
			var recipe = new Recipe("酸香番茄炒蛋", new[] { "tomato", "tomato", "egg" });

			EventBus.OrderConfirmed.Publish(recipe);

			Assert.AreEqual(1, received.Count);
			Assert.AreSame(recipe, received[0]);
		}

		[Test]
		public void OrderStateChanged_Publish_DeliversEveryState()
		{
			var received = Capture(EventBus.OrderStateChanged);
			var states = (OrderState[])Enum.GetValues(typeof(OrderState));

			foreach (OrderState state in states)
			{
				EventBus.OrderStateChanged.Publish(state);
			}

			CollectionAssert.AreEqual(states, received);
		}

		[Test]
		public void DishCompleted_Publish_DeliversPayload()
		{
			var received = Capture(EventBus.DishCompleted);
			DishRecord record = MakeRecord();

			EventBus.DishCompleted.Publish(record);

			Assert.AreEqual(1, received.Count);
			Assert.AreSame(record, received[0]);
		}

		[Test]
		public void RecordShelved_Publish_DeliversPayload()
		{
			var received = Capture(EventBus.RecordShelved);

			EventBus.RecordShelved.Publish(new RecordShelvedPayload(3, 1));

			Assert.AreEqual(1, received.Count);
			Assert.AreEqual(3, received[0].RecordIndex);
			Assert.AreEqual(1, received[0].Slot);
		}

		[Test]
		public void ModifiersChanged_Publish_InvokesSubscriber()
		{
			int calls = 0;
			EventBus.ModifiersChanged.Subscribe(() => calls++);

			EventBus.ModifiersChanged.Publish();

			Assert.AreEqual(1, calls);
		}

		[Test]
		public void UpgradePurchased_Publish_DeliversPayload()
		{
			var received = Capture(EventBus.UpgradePurchased);

			EventBus.UpgradePurchased.Publish(new UpgradePurchasedPayload("fridge_speed", 3));

			Assert.AreEqual(1, received.Count);
			Assert.AreEqual("fridge_speed", received[0].UpgradeId);
			Assert.AreEqual(3, received[0].NewLevel);
		}

		[Test]
		public void SaveRequested_Publish_DeliversPayload()
		{
			var received = Capture(EventBus.SaveRequested);

			EventBus.SaveRequested.Publish(new SaveRequestedPayload("dish_completed"));

			Assert.AreEqual(1, received.Count);
			Assert.AreEqual("dish_completed", received[0].Reason);
		}

		[Test]
		public void Publish_MultipleSubscribers_AllReceiveInSubscriptionOrder()
		{
			var order = new List<string>();
			EventBus.IngredientGenerated.Subscribe(p => order.Add("a:" + p.IngredientId));
			EventBus.IngredientGenerated.Subscribe(p => order.Add("b:" + p.IngredientId));

			EventBus.IngredientGenerated.Publish(Prod("salt"));

			CollectionAssert.AreEqual(new[] { "a:salt", "b:salt" }, order);
		}

		[Test]
		public void Publish_NoSubscribers_DoesNotThrowOrReport()
		{
			var errors = CaptureErrors();

			Assert.DoesNotThrow(() => EventBus.GoldChanged.Publish(new GoldChangedPayload(0, 0)));
			Assert.DoesNotThrow(() => EventBus.ModifiersChanged.Publish());
			Assert.DoesNotThrow(() => EventBus.InputTapped.Publish());
			Assert.IsEmpty(errors);
		}

		// ---- 訂閱 / 取消 ----

		[Test]
		public void Subscribe_Null_Throws()
		{
			Assert.Throws<ArgumentNullException>(() => EventBus.GoldChanged.Subscribe(null));
			Assert.Throws<ArgumentNullException>(() => EventBus.ModifiersChanged.Subscribe(null));
		}

		[Test]
		public void Subscribe_SameHandlerTwice_ReceivesOnce()
		{
			var received = new List<FridgeProduction>();
			Action<FridgeProduction> handler = received.Add;

			EventBus.IngredientGenerated.Subscribe(handler);
			EventBus.IngredientGenerated.Subscribe(handler);
			EventBus.IngredientGenerated.Publish(Prod("egg"));

			Assert.AreEqual(1, EventBus.IngredientGenerated.SubscriberCount);
			Assert.AreEqual(1, received.Count);
		}

		[Test]
		public void Unsubscribe_StopsDelivery()
		{
			var received = new List<FridgeProduction>();
			Action<FridgeProduction> handler = received.Add;
			EventBus.IngredientGenerated.Subscribe(handler);

			EventBus.IngredientGenerated.Unsubscribe(handler);
			EventBus.IngredientGenerated.Publish(Prod("egg"));

			Assert.IsEmpty(received);
			Assert.AreEqual(0, EventBus.IngredientGenerated.SubscriberCount);
		}

		[Test]
		public void Unsubscribe_ParameterlessChannel_StopsDelivery()
		{
			int calls = 0;
			Action handler = () => calls++;
			EventBus.EarlyCookRequested.Subscribe(handler);

			EventBus.EarlyCookRequested.Unsubscribe(handler);
			EventBus.EarlyCookRequested.Publish();

			Assert.AreEqual(0, calls);
		}

		[Test]
		public void Unsubscribe_OnlyRemovesThatHandler()
		{
			var a = new List<FridgeProduction>();
			var b = new List<FridgeProduction>();
			Action<FridgeProduction> handlerA = a.Add;
			EventBus.IngredientGenerated.Subscribe(handlerA);
			EventBus.IngredientGenerated.Subscribe(b.Add);

			EventBus.IngredientGenerated.Unsubscribe(handlerA);
			EventBus.IngredientGenerated.Publish(Prod("egg"));

			Assert.IsEmpty(a);
			Assert.AreEqual(1, b.Count);
		}

		[Test]
		public void Unsubscribe_NotSubscribedOrNull_DoesNothing()
		{
			Assert.DoesNotThrow(() => EventBus.IngredientGenerated.Unsubscribe(_ => { }));
			Assert.DoesNotThrow(() => EventBus.IngredientGenerated.Unsubscribe(null));
			Assert.DoesNotThrow(() => EventBus.EarlyCookRequested.Unsubscribe(null));
		}

		// ---- 同頻道重入 ----

		[Test]
		public void SameChannelReentry_NestedPublishNotDispatched_AndReported()
		{
			var errors = CaptureErrors();
			var received = new List<long>();
			EventBus.GoldChanged.Subscribe(p =>
			{
				received.Add(p.NewValue);
				EventBus.GoldChanged.Publish(new GoldChangedPayload(999, 1));
			});

			EventBus.GoldChanged.Publish(new GoldChangedPayload(10, 10));

			CollectionAssert.AreEqual(new[] { 10L }, received, "Nested publish must not be dispatched.");
			Assert.AreEqual(1, errors.Count);
			StringAssert.Contains("'GoldChanged'", errors[0]);
			StringAssert.Contains("re-entrant", errors[0]);
			// 呼叫堆疊應包含本測試類別的呼叫框
			StringAssert.Contains(nameof(EventBusTests), errors[0]);
			Assert.IsFalse(EventBus.GoldChanged.IsDispatching);
		}

		[Test]
		public void SameChannelReentry_ParameterlessChannel_NotDispatched_AndReported()
		{
			var errors = CaptureErrors();
			int calls = 0;
			EventBus.EarlyCookRequested.Subscribe(() =>
			{
				calls++;
				EventBus.EarlyCookRequested.Publish();
			});

			EventBus.EarlyCookRequested.Publish();

			Assert.AreEqual(1, calls);
			Assert.AreEqual(1, errors.Count);
			StringAssert.Contains("'EarlyCookRequested'", errors[0]);
		}

		[Test]
		public void SameChannelReentry_InputTapped_NotDispatched_AndReported()
		{
			// InputTapped 可能被高頻發布；重入（例如訂閱者因輸入又觸發一次輸入）必須被擋下。
			var errors = CaptureErrors();
			int calls = 0;
			EventBus.InputTapped.Subscribe(() =>
			{
				calls++;
				EventBus.InputTapped.Publish();
			});

			EventBus.InputTapped.Publish();

			Assert.AreEqual(1, calls);
			Assert.AreEqual(1, errors.Count);
			StringAssert.Contains("'InputTapped'", errors[0]);
		}

		[Test]
		public void SameChannelReentry_NoReporter_DoesNotThrowAndNotDispatched()
		{
			int calls = 0;
			EventBus.ModifiersChanged.Subscribe(() =>
			{
				calls++;
				EventBus.ModifiersChanged.Publish();
			});

			Assert.DoesNotThrow(() => EventBus.ModifiersChanged.Publish());
			Assert.AreEqual(1, calls);
		}

		[Test]
		public void SameChannelReentry_ChannelUsableAfterwards()
		{
			var errors = CaptureErrors();
			bool reenter = true;
			int calls = 0;
			EventBus.ModifiersChanged.Subscribe(() =>
			{
				calls++;
				if (reenter) EventBus.ModifiersChanged.Publish();
			});

			EventBus.ModifiersChanged.Publish();
			reenter = false;
			EventBus.ModifiersChanged.Publish();

			Assert.AreEqual(2, calls);
			Assert.AreEqual(1, errors.Count);
		}

		[Test]
		public void IndirectReentry_ThroughOtherChannel_IsDetected()
		{
			// GoldChanged → SaveRequested → GoldChanged：第二次 GoldChanged 仍在原派發中，應被擋下
			var errors = CaptureErrors();
			int goldCalls = 0;
			int saveCalls = 0;
			EventBus.GoldChanged.Subscribe(_ =>
			{
				goldCalls++;
				EventBus.SaveRequested.Publish(new SaveRequestedPayload("gold"));
			});
			EventBus.SaveRequested.Subscribe(_ =>
			{
				saveCalls++;
				EventBus.GoldChanged.Publish(new GoldChangedPayload(1, 1));
			});

			EventBus.GoldChanged.Publish(new GoldChangedPayload(0, 0));

			Assert.AreEqual(1, goldCalls);
			Assert.AreEqual(1, saveCalls);
			Assert.AreEqual(1, errors.Count);
			StringAssert.Contains("'GoldChanged'", errors[0]);
		}

		// ---- 跨頻道巢狀 ----

		[Test]
		public void CrossChannelNestedPublish_IsDispatched_WithoutError()
		{
			var errors = CaptureErrors();
			var order = new List<string>();
			EventBus.DishCompleted.Subscribe(_ =>
			{
				order.Add("dish:start");
				EventBus.GoldChanged.Publish(new GoldChangedPayload(50, 50));
				EventBus.SaveRequested.Publish(new SaveRequestedPayload("dish"));
				order.Add("dish:end");
			});
			bool outerDispatchingDuringNested = false;
			EventBus.GoldChanged.Subscribe(p =>
			{
				order.Add("gold:" + p.Delta);
				outerDispatchingDuringNested = EventBus.DishCompleted.IsDispatching;
			});
			EventBus.SaveRequested.Subscribe(p => order.Add("save:" + p.Reason));

			EventBus.DishCompleted.Publish(MakeRecord());

			CollectionAssert.AreEqual(new[] { "dish:start", "gold:50", "save:dish", "dish:end" }, order);
			Assert.IsTrue(outerDispatchingDuringNested);
			Assert.IsEmpty(errors);
			Assert.IsFalse(EventBus.DishCompleted.IsDispatching);
			Assert.IsFalse(EventBus.GoldChanged.IsDispatching);
		}

		[Test]
		public void CrossChannelNested_FridgeFlow_InputTappedThenGeneratedThenLineState()
		{
			// 代表性的 M1 冰箱流程：一次輸入 → 產出事件 → 產線狀態事件，跨頻道巢狀應全部派發、不報錯。
			var errors = CaptureErrors();
			var order = new List<string>();
			EventBus.InputTapped.Subscribe(() =>
			{
				order.Add("tap");
				EventBus.IngredientGenerated.Publish(new FridgeProduction(FridgeLineKind.Normal, 0, "tomato"));
				EventBus.FridgeLineStateChanged.Publish(new FridgeLineStateChangedPayload(FridgeLineKind.Normal, FridgeLineStatus.Counting, 1));
			});
			EventBus.IngredientGenerated.Subscribe(p => order.Add("gen:" + p.IngredientId));
			EventBus.FridgeLineStateChanged.Subscribe(p => order.Add("line:" + p.Status));

			EventBus.InputTapped.Publish();

			CollectionAssert.AreEqual(new[] { "tap", "gen:tomato", "line:Counting" }, order);
			Assert.IsEmpty(errors);
		}

		// ---- 派發中取消 / 新增訂閱（快照語意） ----

		[Test]
		public void UnsubscribeDuringDispatch_DoesNotThrow_RemovedHandlerStillGetsCurrentEvent()
		{
			var errors = CaptureErrors();
			int secondCalls = 0;
			Action second = () => secondCalls++;
			Action first = () => EventBus.ModifiersChanged.Unsubscribe(second);
			EventBus.ModifiersChanged.Subscribe(first);
			EventBus.ModifiersChanged.Subscribe(second);

			Assert.DoesNotThrow(() => EventBus.ModifiersChanged.Publish());
			Assert.AreEqual(1, secondCalls, "Snapshot: handler removed mid-dispatch still receives the current event.");

			EventBus.ModifiersChanged.Publish();
			Assert.AreEqual(1, secondCalls, "Removed handler must not receive later events.");
			Assert.IsEmpty(errors);
		}

		[Test]
		public void UnsubscribeSelfDuringDispatch_DoesNotThrow_AndOthersStillReceive()
		{
			var errors = CaptureErrors();
			int selfCalls = 0;
			int otherCalls = 0;
			Action<FridgeProduction> self = null;
			self = _ =>
			{
				selfCalls++;
				EventBus.IngredientGenerated.Unsubscribe(self);
			};
			EventBus.IngredientGenerated.Subscribe(self);
			EventBus.IngredientGenerated.Subscribe(_ => otherCalls++);

			EventBus.IngredientGenerated.Publish(Prod("egg"));
			EventBus.IngredientGenerated.Publish(Prod("egg"));

			Assert.AreEqual(1, selfCalls);
			Assert.AreEqual(2, otherCalls);
			Assert.IsEmpty(errors);
		}

		[Test]
		public void SubscribeDuringDispatch_DoesNotThrow_NewHandlerOnlyGetsLaterEvents()
		{
			var errors = CaptureErrors();
			int lateCalls = 0;
			Action late = () => lateCalls++;
			EventBus.ModifiersChanged.Subscribe(() => EventBus.ModifiersChanged.Subscribe(late));

			Assert.DoesNotThrow(() => EventBus.ModifiersChanged.Publish());
			Assert.AreEqual(0, lateCalls, "Snapshot: handler added mid-dispatch must not receive the current event.");

			EventBus.ModifiersChanged.Publish();
			Assert.AreEqual(1, lateCalls);
			Assert.IsEmpty(errors);
		}

		// ---- 訂閱者拋例外 ----

		[Test]
		public void SubscriberThrows_OthersStillReceive_AndReported()
		{
			var errors = CaptureErrors();
			var received = new List<long>();
			EventBus.GoldChanged.Subscribe(_ => throw new InvalidOperationException("boom-from-subscriber"));
			EventBus.GoldChanged.Subscribe(p => received.Add(p.NewValue));

			Assert.DoesNotThrow(() => EventBus.GoldChanged.Publish(new GoldChangedPayload(7, 7)));

			CollectionAssert.AreEqual(new[] { 7L }, received);
			Assert.AreEqual(1, errors.Count);
			StringAssert.Contains("'GoldChanged'", errors[0]);
			StringAssert.Contains("boom-from-subscriber", errors[0]);
			StringAssert.Contains(nameof(InvalidOperationException), errors[0]);
			Assert.IsFalse(EventBus.GoldChanged.IsDispatching);
		}

		[Test]
		public void SubscriberThrows_ParameterlessChannel_OthersStillReceive_AndReported()
		{
			var errors = CaptureErrors();
			int calls = 0;
			EventBus.EarlyCookRequested.Subscribe(() => throw new InvalidOperationException("boom"));
			EventBus.EarlyCookRequested.Subscribe(() => calls++);

			Assert.DoesNotThrow(() => EventBus.EarlyCookRequested.Publish());

			Assert.AreEqual(1, calls);
			Assert.AreEqual(1, errors.Count);
			StringAssert.Contains("'EarlyCookRequested'", errors[0]);
		}

		[Test]
		public void SubscriberThrows_NoReporter_DoesNotThrow_OthersStillReceive()
		{
			int calls = 0;
			EventBus.ModifiersChanged.Subscribe(() => throw new InvalidOperationException("boom"));
			EventBus.ModifiersChanged.Subscribe(() => calls++);

			Assert.DoesNotThrow(() => EventBus.ModifiersChanged.Publish());
			Assert.AreEqual(1, calls);
		}

		[Test]
		public void ReporterItselfThrows_DispatchContinues()
		{
			EventBus.ErrorReporter = _ => throw new InvalidOperationException("reporter broke");
			int calls = 0;
			EventBus.ModifiersChanged.Subscribe(() => throw new InvalidOperationException("boom"));
			EventBus.ModifiersChanged.Subscribe(() => calls++);

			Assert.DoesNotThrow(() => EventBus.ModifiersChanged.Publish());
			Assert.AreEqual(1, calls);
			Assert.IsFalse(EventBus.ModifiersChanged.IsDispatching);
		}

		// ---- ResetAll ----

		[Test]
		public void ResetAll_ClearsSubscribersAndReporter()
		{
			int calls = 0;
			EventBus.ModifiersChanged.Subscribe(() => calls++);
			var gold = Capture(EventBus.GoldChanged);
			EventBus.ErrorReporter = _ => { };

			EventBus.ResetAll();
			EventBus.ModifiersChanged.Publish();
			EventBus.GoldChanged.Publish(new GoldChangedPayload(1, 1));

			Assert.AreEqual(0, calls);
			Assert.IsEmpty(gold);
			Assert.IsNull(EventBus.ErrorReporter);
			foreach (EventChannelBase channel in EventBus.Channels)
			{
				Assert.AreEqual(0, channel.SubscriberCount, channel.Name);
				Assert.IsFalse(channel.IsDispatching, channel.Name);
			}
		}

		[Test]
		public void ResetAll_DuringDispatch_ClearsDispatchingState()
		{
			bool dispatchingAfterReset = true;
			EventBus.ModifiersChanged.Subscribe(() =>
			{
				EventBus.ResetAll();
				dispatchingAfterReset = EventBus.ModifiersChanged.IsDispatching;
			});

			EventBus.ModifiersChanged.Publish();

			Assert.IsFalse(dispatchingAfterReset);
			Assert.IsFalse(EventBus.ModifiersChanged.IsDispatching);
		}

		[Test]
		public void ResetAll_CoversEveryChannelField()
		{
			// 防新增頻道漏掉：EventBus 上每個頻道欄位都必須已註冊，且 ResetAll 後無殘留訂閱
			var fields = new List<FieldInfo>(ChannelFields());
			Assert.AreEqual(ExpectedChannelCount, fields.Count, "Technical spec 3.2 v1.0 M1 subset: update ExpectedChannelCount together with the channel list.");
			Assert.AreEqual(fields.Count, EventBus.Channels.Count, "Every channel field must be registered (created via Register).");

			foreach (FieldInfo field in fields)
			{
				Assert.IsTrue(field.IsInitOnly, $"{field.Name} should be static readonly.");
				var channel = (EventChannelBase)field.GetValue(null);
				Assert.IsNotNull(channel, field.Name);
				CollectionAssert.Contains(EventBus.Channels, channel, $"{field.Name} is not registered.");

				SubscribeNoop(channel);
				Assert.AreEqual(1, channel.SubscriberCount, field.Name);
			}

			EventBus.ResetAll();

			foreach (FieldInfo field in fields)
			{
				var channel = (EventChannelBase)field.GetValue(null);
				Assert.AreEqual(0, channel.SubscriberCount, $"{field.Name} still has subscribers after ResetAll.");
			}
		}

		[Test]
		public void ChannelNames_MatchFieldNames_AndAreUnique()
		{
			var names = new HashSet<string>(StringComparer.Ordinal);
			foreach (FieldInfo field in ChannelFields())
			{
				var channel = (EventChannelBase)field.GetValue(null);
				Assert.AreEqual(field.Name, channel.Name);
				Assert.IsTrue(names.Add(channel.Name), $"Duplicate channel name '{channel.Name}'.");
			}
		}

		[Test]
		public void M1Channels_AreAllRegistered()
		{
			// 技術文件 3.2 v1.0 的 M1 子集（9 條）必須存在且已註冊。
			var m1 = new EventChannelBase[]
			{
				EventBus.InputTapped,
				EventBus.FridgeSlotChanged,
				EventBus.IngredientGenerated,
				EventBus.FridgeLineStateChanged,
				EventBus.IngredientTaken,
				EventBus.PotAreaModeChanged,
				EventBus.PrepAreaChanged,
				EventBus.IngredientDiscarded,
				EventBus.EarlyCookRequested,
			};

			foreach (EventChannelBase channel in m1)
			{
				CollectionAssert.Contains(EventBus.Channels, channel, channel.Name);
			}
		}
	}
}
