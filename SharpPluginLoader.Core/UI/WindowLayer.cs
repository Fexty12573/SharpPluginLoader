namespace SharpPluginLoader.Core.UI;

/// <summary>
/// The layers the game puts its windows on. A window is drawn over all windows on lower layers.
/// </summary>
/// <remarks>
/// The comments list the classes that use each layer. Classes marked with * switch between several layers. <br/>
/// The game does not use the layers 0x09, 0x19, 0x1C, 0x42, 0x44, 0x5B, 0x62, 0x63, 0x64, 0x7D.
/// </remarks>
public static class WindowLayer
{
    /// <summary>
    /// The layer of every window that does not set one. uCinemaScope*, uGUITitleDataSelectBack
    /// </summary>
    public const int Background = 0x01;

    /// <summary>
    /// uGUIHudDamage
    /// </summary>
    public const int HudDamage = 0x02;

    /// <summary>
    /// uGUIHudIconBarter, uGUIHudIconHead
    /// </summary>
    public const int HudHeadIcon = 0x03;

    /// <summary>
    /// uGUIHudNameHead
    /// </summary>
    public const int HudHeadName = 0x04;

    /// <summary>
    /// uGUIButtonView, uGUIHudExGauge, uGUIHudLockOn, uGUIHudOperations, uGUIHudPopInfo, uGUIHudWeaponLockOn
    /// </summary>
    public const int HudLockOn = 0x05;

    /// <summary>
    /// uGUICommonTimer, uGUIHudClock, uGUIHudFrost, uGUIHudResultMenu
    /// </summary>
    public const int HudClock = 0x06;

    /// <summary>
    /// uGUIHudActiveSkill, uGUIHudGauge, uGUIHudName, uGUIHudVoiceChat
    /// </summary>
    public const int HudGauge = 0x07;

    /// <summary>
    /// uGUIHudSlinger
    /// </summary>
    public const int HudSlinger = 0x08;

    /// <summary>
    /// uGUIHudLoginBonus
    /// </summary>
    public const int HudLoginBonus = 0x0A;

    /// <summary>
    /// uGUIHudRadar
    /// </summary>
    public const int HudRadar = 0x0B;

    /// <summary>
    /// uGUIHudRideGauge
    /// </summary>
    public const int HudRideGauge = 0x0C;

    /// <summary>
    /// uGUIHudTargetCamera
    /// </summary>
    public const int HudTargetCamera = 0x0D;

    /// <summary>
    /// uGUIHudBinoculars
    /// </summary>
    public const int HudBinoculars = 0x0E;

    /// <summary>
    /// uGUIHudQuestInfo
    /// </summary>
    public const int HudQuestInfo = 0x0F;

    /// <summary>
    /// uGUIHudPhoto
    /// </summary>
    public const int HudPhoto = 0x10;

    /// <summary>
    /// uGUIFacilityBack, uGUIQuestExInfo, uGUISignboard
    /// </summary>
    public const int Signboard = 0x11;

    /// <summary>
    /// uGUITopMenuList
    /// </summary>
    public const int TopMenuList = 0x12;

    /// <summary>
    /// uGUIHudStartMenuIcon
    /// </summary>
    public const int HudStartMenuIcon = 0x13;

    /// <summary>
    /// uGUIItemWindowReplace, uGUIStartMenu
    /// </summary>
    public const int StartMenu = 0x14;

    /// <summary>
    /// uGUIOpenMyHouseInfo, uGUIShortCutEditWindow
    /// </summary>
    public const int ShortcutEdit = 0x15;

    /// <summary>
    /// uGUIGuildCardList, uGUIHudItemWindow, uGUIRingMake, uGUISessionMemberList*
    /// </summary>
    public const int HudItemWindow = 0x16;

    /// <summary>
    /// uGUIEquipDressUpBooth, uGUIFairytale, uGUIFigurePreview, uGUIGuildCard, uGUIJukebox
    /// </summary>
    public const int GuildCard = 0x17;

    /// <summary>
    /// uGUIEnemyLog, uGUIItemLog, uGUIMenuLevelDown, uGUITraceMenu
    /// </summary>
    public const int EnemyLog = 0x18;

    /// <summary>
    /// uGUILeadersMissionClear
    /// </summary>
    public const int LeadersMissionClear = 0x1A;

    /// <summary>
    /// uGUILeadersDelivery, uGUILeadersMission, uGUILeadersQuest
    /// </summary>
    public const int LeadersMission = 0x1B;

    /// <summary>
    /// uGUIDeliver, uGUIMenuTreasure
    /// </summary>
    public const int Deliver = 0x1D;

    /// <summary>
    /// uGUITraderStatus
    /// </summary>
    public const int TraderStatus = 0x1E;

    /// <summary>
    /// uGUIFriendSelect, uGUITrader, uGUITraderSetting
    /// </summary>
    public const int Trader = 0x1F;

    /// <summary>
    /// uGUIKitchen00, uGUILeadersStatus, uGUIRingStatus
    /// </summary>
    public const int Kitchen0 = 0x20;

    /// <summary>
    /// uGUIKitchen01, uGUIYorozu, uGUIYorozuResult
    /// </summary>
    public const int Kitchen1 = 0x21;

    /// <summary>
    /// uGUIKitchen02
    /// </summary>
    public const int Kitchen2 = 0x22;

    /// <summary>
    /// uGUISteam
    /// </summary>
    public const int Steam = 0x23;

    /// <summary>
    /// uGUIHudPopIcon
    /// </summary>
    public const int HudPopIcon = 0x24;

    /// <summary>
    /// uGUIBundleReceipt
    /// </summary>
    public const int BundleReceipt = 0x25;

    /// <summary>
    /// uGUICloset, uGUIEquipBox, uGUIExpedition, uGUIItemMakeList, uGUILobbySelect, uGUIMenuOption, uGUIPugeeCloth,
    /// uGUIRingMenu, uGUISelectPerson, uGUITipsList, uGUITutorialList
    /// </summary>
    public const int Menu = 0x26;

    /// <summary>
    /// uGUIEquipPlMenu
    /// </summary>
    public const int EquipPlayerMenu = 0x27;

    /// <summary>
    /// uGUIAlbumNpc, uGUIBoxItemReplace, uGUICustomizeFurniture, uGUIDLCMenu, uGUIEquipAmuletUpgrade,
    /// uGUIEquipArmorShop, uGUIEquipArmorUpgrade, uGUIEquipBowgunCustomize, uGUIEquipCharm, uGUIEquipCraftShop,
    /// uGUIEquipInsectElement, uGUIEquipLimitBreak, uGUIEquipNewLimitBreak, uGUIEquipWeaponUpgrade,
    /// uGUIEquipWeaponUpgradeEm117, uGUIExReward, uGUIFigureList, uGUIHudCustomize, uGUIItemShop, uGUILabEcology,
    /// uGUILoginBonus, uGUIMaka, uGUIPlant, uGUISelectPlace, uGUISetAnimal
    /// </summary>
    public const int Facility = 0x28;

    /// <summary>
    /// uGUICardList
    /// </summary>
    public const int CardList = 0x29;

    /// <summary>
    /// uGUICard
    /// </summary>
    public const int Card = 0x2A;

    /// <summary>
    /// uGUICardSetting
    /// </summary>
    public const int CardSetting = 0x2B;

    /// <summary>
    /// uGUIChat*
    /// </summary>
    public const int Chat = 0x2C;

    /// <summary>
    /// uGUIHudTrialList
    /// </summary>
    public const int HudTrialList = 0x2D;

    /// <summary>
    /// uGUIBoxItemMySet, uGUIBoxItemSell, uGUIFurnitureMyset, uGUIItemPouch
    /// </summary>
    public const int ItemPouch = 0x2E;

    /// <summary>
    /// uGUIItemMakeBase, uGUIRingShortcutEditor
    /// </summary>
    public const int ItemMake = 0x2F;

    /// <summary>
    /// uGUIHunterNote
    /// </summary>
    public const int HunterNote = 0x30;

    /// <summary>
    /// uGUIEGCGuide, uGUINoteRight
    /// </summary>
    public const int HunterNoteRight = 0x31;

    /// <summary>
    /// uGUIMonsterGuide, uGUIWeaponGuide
    /// </summary>
    public const int MonsterGuide = 0x32;

    /// <summary>
    /// uGUISupplyBox
    /// </summary>
    public const int SupplyBox = 0x33;

    /// <summary>
    /// uGUIEquipMySet, uGUIEquipSkillGem
    /// </summary>
    public const int EquipMySet = 0x34;

    /// <summary>
    /// uGUIEquipFilterResult
    /// </summary>
    public const int EquipFilterResult = 0x35;

    /// <summary>
    /// uGUIArmorColor, uGUIEquipOuter
    /// </summary>
    public const int EquipOuter = 0x36;

    /// <summary>
    /// uGUIArmWrestling
    /// </summary>
    public const int ArmWrestling = 0x37;

    /// <summary>
    /// uGUIWishList
    /// </summary>
    public const int WishList = 0x38;

    /// <summary>
    /// uGUIGroupList, uGUISessionMemberList*
    /// </summary>
    public const int SessionMemberList = 0x39;

    /// <summary>
    /// uGUILateJoinMemberList
    /// </summary>
    public const int LateJoinMemberList = 0x3A;

    /// <summary>
    /// uGUIItemMakeChild0
    /// </summary>
    public const int ItemMakeChild0 = 0x3B;

    /// <summary>
    /// uGUIItemMakeChild1
    /// </summary>
    public const int ItemMakeChild1 = 0x3C;

    /// <summary>
    /// uGUIItemMakeChild2
    /// </summary>
    public const int ItemMakeChild2 = 0x3D;

    /// <summary>
    /// uGUIQuestFilter, uGUIQuestTop
    /// </summary>
    public const int QuestTop = 0x3E;

    /// <summary>
    /// uGUIQuestSelect
    /// </summary>
    public const int QuestSelect = 0x3F;

    /// <summary>
    /// uGUIAnnounce, uGUIAnnounceQuest, uGUIAnnounceRich, uGUIAnnounceTreasure, uGUITu4RewardAnnounce
    /// </summary>
    public const int Announce = 0x40;

    /// <summary>
    /// uGUICounterMap
    /// </summary>
    public const int CounterMap = 0x41;

    /// <summary>
    /// uGUIArenaCounter
    /// </summary>
    public const int ArenaCounter = 0x43;

    /// <summary>
    /// uGUIStatusSideBar
    /// </summary>
    public const int StatusSideBar = 0x45;

    /// <summary>
    /// uGUIItemReplace, uGUIItemReplaceSub
    /// </summary>
    public const int ItemReplace = 0x46;

    /// <summary>
    /// uGUIPhotoAlbum
    /// </summary>
    public const int PhotoAlbum = 0x47;

    /// <summary>
    /// uGUIEcologyMap, uGUIMeetingMapMaster
    /// </summary>
    public const int EcologyMap = 0x48;

    /// <summary>
    /// uGUICommonTutorial
    /// </summary>
    public const int CommonTutorial = 0x49;

    /// <summary>
    /// uGUIHudItemRingShortcut
    /// </summary>
    public const int HudItemRingShortcut = 0x4A;

    /// <summary>
    /// uGUITitle, uGUITitleDataSelect, uGUITitleSaveInfo
    /// </summary>
    public const int Title = 0x4B;

    /// <summary>
    /// uGUIOption, uGUISelectLanguage, uGUITitleNews, uGUIViewModeOption
    /// </summary>
    public const int Option = 0x4C;

    /// <summary>
    /// uGUIBrightness, uGUIBrightnessHDR, uGUIColorSupport, uGUIGraphicsOption, uGUIGraphicsSetting, uGUIHDRSetting,
    /// uGUIKeyboardConfig2*, uGUIShowCopyLight, uGUISoundSetting
    /// </summary>
    public const int OptionDetail = 0x4D;

    /// <summary>
    /// uGUICharaMake, uGUIOtomoMake
    /// </summary>
    public const int CharaMake = 0x4E;

    /// <summary>
    /// uGUIGallery
    /// </summary>
    public const int Gallery = 0x4F;

    /// <summary>
    /// uGUIOnlineAnnouncer
    /// </summary>
    public const int OnlineAnnouncer = 0x50;

    /// <summary>
    /// uGUIStaffRollSimple*
    /// </summary>
    public const int StaffRollSimple = 0x51;

    /// <summary>
    /// uGUICommonButtonAssign
    /// </summary>
    public const int ButtonAssign = 0x52;

    /// <summary>
    /// uGUIKeyConfigMySetPc, uGUIMapEgcMenu, uGUIPhotoCopyLight, uGUIQuestPrepare, uGUISubMenuList
    /// </summary>
    public const int SubMenu = 0x53;

    /// <summary>
    /// uGUISessionMemberList*
    /// </summary>
    public const int SessionMemberListFront = 0x54;

    /// <summary>
    /// uGUINumSelectGeneric, uGUINumSelectPrice
    /// </summary>
    public const int NumSelect = 0x55;

    /// <summary>
    /// uGUIEquipFilter, uGUIInfoWindow, uGUIItemSend
    /// </summary>
    public const int InfoWindow = 0x56;

    /// <summary>
    /// uGUIHudQuest, uGUIMeetingMap, uGUIMeetingMapEvent, uGUIQuestAccept
    /// </summary>
    public const int QuestAccept = 0x57;

    /// <summary>
    /// uGUICommonSubtitle*, uGUIHudWTalkChoice
    /// </summary>
    public const int Subtitle = 0x58;

    /// <summary>
    /// uGUICommonDialog*
    /// </summary>
    public const int Dialog = 0x59;

    /// <summary>
    /// uGUIEm103ExThankYou, uGUIReward, uGUIThankYou
    /// </summary>
    public const int Reward = 0x5A;

    /// <summary>
    /// uGUIRewardsList
    /// </summary>
    public const int RewardsList = 0x5C;

    /// <summary>
    /// uGUIMoney, uGUIPoint
    /// </summary>
    public const int Money = 0x5D;

    /// <summary>
    /// uGUICommonTextOperation*
    /// </summary>
    public const int ButtonGuide = 0x5E;

    /// <summary>
    /// uGUIHudTutorialParts
    /// </summary>
    public const int HudTutorialParts = 0x5F;

    /// <summary>
    /// uGUIHudTutorial
    /// </summary>
    public const int HudTutorial = 0x60;

    /// <summary>
    /// uGUIStaffRoll*, uGUIStaffRollSlugger*
    /// </summary>
    public const int StaffRollBack = 0x61;

    /// <summary>
    /// uGUIKeyboardConfig2*, uGUIStaffRoll*, uGUIStaffRollSlugger*
    /// </summary>
    public const int StaffRoll = 0x65;

    /// <summary>
    /// uGUIStaffRollSimple*
    /// </summary>
    public const int StaffRollSimpleFront = 0x66;

    /// <summary>
    /// uGUICommonSubtitle*
    /// </summary>
    public const int SubtitleFront = 0x67;

    /// <summary>
    /// uGUIEndingName, uGUIStageIntroduction
    /// </summary>
    public const int StageIntroduction = 0x68;

    /// <summary>
    /// uGUICollaboQuestProcess, uGUIEventCollabo, uGUIEventLogo
    /// </summary>
    public const int EventLogo = 0x69;

    /// <summary>
    /// uCinemaScope*, uGUIKitchenInfo
    /// </summary>
    public const int CinemaScope = 0x6A;

    /// <summary>
    /// uGUICommonLoading, uGUICommonSaveLoad, uGUILogo, uGUIMatch
    /// </summary>
    public const int Loading = 0x6B;

    /// <summary>
    /// uGUICommonSaving, uGUICommonTextOperation*
    /// </summary>
    public const int Saving = 0x6C;

    /// <summary>
    /// uGUITicketWindow
    /// </summary>
    public const int TicketWindow = 0x6D;

    /// <summary>
    /// uGUINotice, uGUIPanelTutorial
    /// </summary>
    public const int Notice = 0x6E;

    /// <summary>
    /// uGUIChat*, uGUIChatSimplicity, uGUIGallerySkip
    /// </summary>
    public const int ChatSimplicity = 0x6F;

    /// <summary>
    /// uGUIFixedPhrase
    /// </summary>
    public const int FixedPhrase = 0x70;

    /// <summary>
    /// uGUIChatStamp
    /// </summary>
    public const int ChatStamp = 0x71;

    /// <summary>
    /// uGUIChatMemberList
    /// </summary>
    public const int ChatMemberList = 0x72;

    /// <summary>
    /// uGUIGesture
    /// </summary>
    public const int Gesture = 0x73;

    /// <summary>
    /// uGUICharacterInputDialog
    /// </summary>
    public const int CharacterInputDialog = 0x74;

    /// <summary>
    /// uGUICharacterInput
    /// </summary>
    public const int CharacterInput = 0x75;

    /// <summary>
    /// uGUICommonMessageWindow, uGUIGdprWindow
    /// </summary>
    public const int MessageWindow = 0x76;

    /// <summary>
    /// uGUIImeVerificationForm
    /// </summary>
    public const int ImeVerification = 0x77;

    /// <summary>
    /// uGUIPluralSelectWindow*
    /// </summary>
    public const int PluralSelectWindow = 0x78;

    /// <summary>
    /// uGUICommonSelectWindow, uGUIEngagePrompt, uGUINGWordNameChangeConfirm
    /// </summary>
    public const int SelectWindow = 0x79;

    /// <summary>
    /// uGUIPluralNetworkWindow, uGUIPluralSelectWindow*
    /// </summary>
    public const int PluralNetworkWindow = 0x7A;

    /// <summary>
    /// uGUICommonDialog*, uGUINetworkErrorWindow
    /// </summary>
    public const int NetworkError = 0x7B;

    /// <summary>
    /// uGUIVoiceChatMemberList
    /// </summary>
    public const int VoiceChatMemberList = 0x7C;

    /// <summary>
    /// uGUICommonCursor
    /// </summary>
    public const int Cursor = 0x7E;

    /// <summary>
    /// uGUIDebug
    /// </summary>
    public const int Debug = 0x7F;
}
