using AGVROSEmulator.GPMRosMessageNet.Actions;
using AGVROSEmulator.GPMRosMessageNet.Messages;
using AGVROSEmulator.GPMRosMessageNet.Messages.SickMsg;
using AGVROSEmulator.GPMRosMessageNet.Services;
using AGVROSEmulator.IOModule;
using Newtonsoft.Json;
using RosSharp.RosBridgeClient;
using RosSharp.RosBridgeClient.Actionlib;

namespace AGVROSEmulator.AGVRos
{
    public class AGVEmu : Configurable
    {
        internal ModuleInformation moduleInfo = new ModuleInformation();
        RosSocket rosSocket;
        TaskCommandActionServer actionServer;

        WagoIOModule IOModule => Utility.IOModule;
        public void Initialize()
        {
            rosSocket = new RosSocket(new RosSharp.RosBridgeClient.Protocols.WebSocketNetProtocol(RosbridgeServerUrl));
            rosSocket.protocol.OnClosed += Protocol_OnClosed;
            InitModuleInfoData();
            AdvertiseServices();
            InitNewTaskCommandActionServer();
            PublishModuleInfo();
            PublishLocalization();
        }

        private void Protocol_OnClosed(object? sender, EventArgs e)
        {
            Console.WriteLine("Ros斷線 嘗試重新初始化");
            Initialize();
        }

        private void InitModuleInfoData()
        {
            moduleInfo = new ModuleInformation()
            {
                Action_Driver = new DriverState
                {
                    position = 0,
                },
                nav_state = new NavigationState
                {
                    lastVisitedNode = new RosSharp.RosBridgeClient.MessageTypes.Std.Int32(50),
                    robotPose = new RosSharp.RosBridgeClient.MessageTypes.Geometry.PoseStamped()
                    {
                    },
                    robotDirect = 0

                },
                Battery = new BatteryState()
                {
                    batteryLevel = 99,
                    batteryID = 0
                },
                reader = new BarcodeReaderState()
                {
                    tagID = 50,
                }
            };
        }

        private async void PublishModuleInfo()
        {
            string id = rosSocket.Advertise<ModuleInformation>("/module_information");
            await Task.Delay(1).ConfigureAwait(false);
            _ = Task.Run(async () =>
            {
                while (true)
                {
                    moduleInfo.nav_state.lastVisitedNode.data = actionServer.lastVisitedTag;
                    moduleInfo.nav_state.robotPose.header.stamp.secs = (uint)DateTime.Now.Ticks;
                    moduleInfo.nav_state.robotPose.pose.position = actionServer.currentCoordination;
                    moduleInfo.nav_state.robotPose.pose.orientation = actionServer.orientation;
                    moduleInfo.reader.tagID = (uint)actionServer.barcodeReadTag;
                    moduleInfo.reader.theta = actionServer.currentAngle;
                    rosSocket.Publish(id, moduleInfo);
                    await Task.Delay(100).ConfigureAwait(false);
                }
            });
        }

        /// <summary>
        /// 車載訂閱 localizationcontroller/out/localizationcontroller_result_message_0502。
        /// loc_status 10 為定位正常；map_match_status 90 為比對率 0.9（Good）。
        /// </summary>
        private void PublishLocalization()
        {
            string id = rosSocket.Advertise<LocalizationControllerResultMessage0502>(
                "localizationcontroller/out/localizationcontroller_result_message_0502");
            ulong telegramCount = 0;
            _ = Task.Run(async () =>
            {
                while (true)
                {
                    telegramCount++;
                    long xMillimeters = (long)Math.Round(actionServer.currentCoordination.x * 1000.0);
                    long yMillimeters = (long)Math.Round(actionServer.currentCoordination.y * 1000.0);
                    int headingMillidegrees = (int)Math.Round(actionServer.currentAngle * 1000.0);
                    rosSocket.Publish(id, new LocalizationControllerResultMessage0502
                    {
                        telegram_count = telegramCount,
                        timestamp = (ulong)DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() * 1000UL,
                        x = xMillimeters,
                        y = yMillimeters,
                        heading = headingMillidegrees,
                        loc_status = 10,
                        map_match_status = 90,
                        sync_timestamp_valid = 1
                    });
                    await Task.Delay(100).ConfigureAwait(false);
                }
            });
        }

        private void HandleModuleInformation(ModuleInformation t)
        {
            //Console.WriteLine(JsonConvert.SerializeObject(t, Formatting.Indented));
        }

        /// <summary>
        /// 建立服務
        /// </summary>
        internal virtual void AdvertiseServices()
        {
            rosSocket.AdvertiseService<CSTReaderCommandRequest, CSTReaderCommandResponse>("/CSTReader_action", CstReaderServiceCallack);
            rosSocket.AdvertiseService<VerticalCommandRequest, VerticalCommandResponse>("/command_action", VerticalActionCallback);
            rosSocket.AdvertiseService<VerticalCommandRequest, VerticalCommandResponse>("/command_actionm", BatteryLockActionRequestHandler);
            rosSocket.AdvertiseService<SetcurrentTagIDRequest, SetcurrentTagIDResponse>("/set_currentTagID", SetCurrentTagRequestHandler);
            rosSocket.AdvertiseService<PinCommandRequest, PinCommandResponse>("/pin_action", PinActionRequestCallBack);
        }

        private bool PinActionRequestCallBack(PinCommandRequest tin, out PinCommandResponse tout)
        {
            tout = new PinCommandResponse
            {
                confirm = true
            };
            Task.Run(async () =>
            {
                await Task.Delay(500);
                //call pin action done service.

                rosSocket.CallService<PinCommandRequest, PinCommandResponse>("/pin_done_action",
                    PinActionDoneCallBack, new PinCommandRequest
                    {
                        command = "done",
                        model = tin.model,
                    });

            });
            return true;
        }

        private void PinActionDoneCallBack(PinCommandResponse t)
        {
            Console.WriteLine(t.confirm);
        }

        /// <summary>
        /// 建立 barcodemovebase server
        /// </summary>
        internal virtual void InitNewTaskCommandActionServer()
        {
            actionServer = new TaskCommandActionServer("/barcodemovebase", rosSocket);
            actionServer.Initialize();
            actionServer.SetChargeStationTags(this.ChargeStationTags);
            actionServer.lastVisitedTag = this.LastVisitTag;
            actionServer.OnAGVParkAtChargeStation += ActionServer_OnAGVParkAtChargeStation;
            actionServer.OnAGVLeaveChargeStation += ActionServer_OnAGVLeaveChargeStation;

            Console.WriteLine("ROS Enum Action Server Created!");
        }

        private void ActionServer_OnAGVLeaveChargeStation(object? sender, EventArgs e)
        {

            moduleInfo.Battery.chargeCurrent = 0;
            moduleInfo.Battery.dischargeCurrent = 2320;
        }

        private void ActionServer_OnAGVParkAtChargeStation(object? sender, EventArgs e)
        {
            if (IOModule.IsRechargeCircuitOpened)
            {
                moduleInfo.Battery.dischargeCurrent = 0;
                moduleInfo.Battery.chargeCurrent = 2000;
            }
        }

        private bool BatteryLockActionRequestHandler(VerticalCommandRequest tin, out VerticalCommandResponse tout)
        {
            tout = new VerticalCommandResponse()
            {
                confirm = true,
            };

            return true;
        }

        private bool VerticalActionCallback(VerticalCommandRequest tin, out VerticalCommandResponse tout)
        {

            if (tin.command == "init" || tin.command == "orig")
            {
                moduleInfo.Action_Driver.position = 0;
                _action_done();
            }
            else if (tin.command == "pose")
            {
                moduleInfo.Action_Driver.position = (float)tin.target;
                _action_done();
            }
            tout = new VerticalCommandResponse()
            {
                confirm = true,
            };

            async Task _action_done()
            {
                rosSocket.CallService<VerticalCommandRequest, VerticalCommandResponse>("/done_action", VertionActionDoneServiceCallback, new VerticalCommandRequest
                {
                    model = tin.model,
                    command = "done",
                });
            }

            return true;
        }

        private void VertionActionDoneServiceCallback(VerticalCommandResponse t)
        {
        }

        private bool CstReaderServiceCallack(CSTReaderCommandRequest tin, out CSTReaderCommandResponse tout)
        {
            tout = new CSTReaderCommandResponse()
            {
                confirm = true
            };

            return true;
        }


        private bool SetCurrentTagRequestHandler(SetcurrentTagIDRequest tin, out SetcurrentTagIDResponse tout)
        {
            Console.WriteLine("定位:" + JsonConvert.SerializeObject(tin));
            bool localized = TryLocalize(tin.tagID, tin.X, tin.Y, tin.angle, out string error);
            tout = new SetcurrentTagIDResponse(localized);
            if (!localized)
                Console.WriteLine(error);
            return true;
        }

        /// <summary>目前模擬車位置。模擬器尚未初始化時回傳 null。</summary>
        public AgvPose GetPose()
        {
            if (actionServer == null)
                return null;

            return new AgvPose
            {
                TagId = actionServer.lastVisitedTag,
                X = actionServer.currentCoordination.x,
                Y = actionServer.currentCoordination.y,
                Angle = actionServer.currentAngle,
                Running = actionServer.isRunning,
                BatteryLevel = moduleInfo.Battery == null ? (byte)0 : moduleInfo.Battery.batteryLevel
            };
        }

        /// <summary>
        /// 把模擬車放到指定站號與座標。定位訊息與 /module_information 都會跟著這組值走。
        /// </summary>
        public bool TryLocalize(int tagId, double x, double y, double angle, out string error)
        {
            if (actionServer == null)
            {
                error = "模擬器尚未連上 rosbridge。";
                return false;
            }

            if (tagId < 0 || tagId > ushort.MaxValue)
            {
                error = "站號必須介於 0 到 65535。";
                return false;
            }

            actionServer.lastVisitedTag = tagId;
            actionServer.currentCoordination = new RosSharp.RosBridgeClient.MessageTypes.Geometry.Point(x, y, 0);
            actionServer.currentAngle = angle;
            actionServer.barcodeReadTag = tagId;
            error = null;
            Console.WriteLine($"定位 {tagId} ({x},{y}) {angle}°");
            return true;
        }

        internal void SetTagReader(uint tag)
        {
            actionServer.barcodeReadTag = (int)tag;
            //moduleInfo.reader.tagID = tag;
        }
    }
}
