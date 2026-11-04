namespace Nikse.SubtitleEdit.Logic.Config.Language;

public class LanguageSubtitleVideoCreator
{
    public string Title { get; set; }
    public string TabStoryboard { get; set; }
    public string TabOptions { get; set; }
    public string AudioSource { get; set; }
    public string AudioPlaceholder { get; set; }
    public string BrowseAudio { get; set; }
    public string ClearAudio { get; set; }
    public string NoAudioSelected { get; set; }
    public string AudioSelectedFromVideoX { get; set; }
    public string AudioSelectedX { get; set; }
    public string QuickActions { get; set; }
    public string ApplySingleImageToAll { get; set; }
    public string ApplySingleImageTooltip { get; set; }
    public string AutoDistributeImages { get; set; }
    public string AutoDistributeImagesTooltip { get; set; }
    public string DefaultEffect { get; set; }
    public string ApplyEffect { get; set; }
    public string NoPreviewImage { get; set; }
    public string EffectLabel { get; set; }
    public string CurrentConfig { get; set; }
    public string DetailedSettingsPrompt { get; set; }
    public string StoryboardSegments { get; set; }
    public string BackgroundX { get; set; }
    public string NoMediaSelected { get; set; }
    public string ChooseImage { get; set; }
    public string TargetSizeHint { get; set; }
    public string OutputFile { get; set; }
    public string ChangeOutput { get; set; }
    public string StartVideoCreation { get; set; }
    public string Cancel { get; set; }
    public string Canceling { get; set; }
    public string OpenFolder { get; set; }
    public string PlayVideo { get; set; }
    public string ReadyToCreateVideo { get; set; }
    public string InitializingPipeline { get; set; }
    public string ExportingAssSubtitles { get; set; }
    public string RenderingSingleImageX { get; set; }
    public string RenderingSegmentsParallelX { get; set; }
    public string RenderingSegmentProgressX { get; set; }
    public string ConcatenatingSegments { get; set; }
    public string MuxingAudioAndBurnInX { get; set; }
    public string CompletedSuccessfullyX { get; set; }
    public string RenderCancelled { get; set; }
    public string FfmpegNotFound { get; set; }
    public string NoSegmentsToRender { get; set; }
    public string PleaseChooseOutputFile { get; set; }
    public string SingleImageAppliedX { get; set; }
    public string FolderImagesDistributedX { get; set; }
    public string FolderNoImagesFound { get; set; }
    public string EffectAppliedX { get; set; }
    public string EffectNone { get; set; }
    public string EffectZoomIn { get; set; }
    public string EffectZoomOut { get; set; }
    public string EffectPanLeft { get; set; }
    public string EffectPanRight { get; set; }
    public string EffectBlurredBackground { get; set; }
    public string EffectVignette { get; set; }
    public string EffectGrayscale { get; set; }
    public string EffectVintageWarm { get; set; }
    public string CustomResolution { get; set; }
    public string TabTextToSpeech { get; set; }
    public string TtsEngine { get; set; }
    public string TtsVoice { get; set; }
    public string TtsLanguage { get; set; }
    public string TtsSpeed { get; set; }
    public string TtsPitch { get; set; }
    public string TtsTestVoice { get; set; }
    public string TtsGenerateForVideo { get; set; }
    public string TtsOpenFullTool { get; set; }
    public string TtsGeneratingProgressX { get; set; }
    public string TtsGeneratedSuccessX { get; set; }
    public string TtsAutoApply { get; set; }
    public string AudioSourceMode { get; set; }
    public string AudioSourceModeFile { get; set; }
    public string AudioSourceModeTts { get; set; }
    public string AudioSourceModeMute { get; set; }
    public string ConfigureTtsPrompt { get; set; }
    public string GenerateTtsNow { get; set; }
    public string TtsAudioReady { get; set; }
    public string GeneratingTtsForVideo { get; set; }
    public string ApplyTtsToVideo { get; set; }
    public string GenerateAndApplyToVideo { get; set; }
    public string MediaLabel { get; set; }
    public string MediaAppliedX { get; set; }
    public string SelectedCountX { get; set; }

    public LanguageSubtitleVideoCreator()
    {
        Title = "Create video from subtitles & media (Subtitle to Video Creator Studio)";
        TabStoryboard = "Storyboard & Editing";
        TabOptions = "Video & Audio Options";
        AudioSource = "Audio source:";
        AudioPlaceholder = "Choose an audio or video file (.mp3, .wav, .m4a, .mp4)...";
        BrowseAudio = "Browse audio...";
        ClearAudio = "Clear";
        NoAudioSelected = "No audio file selected (silent audio will be generated)";
        AudioSelectedFromVideoX = "Audio from current video: {0}";
        AudioSelectedX = "Audio selected: {0}";
        QuickActions = "Quick actions:";
        ApplySingleImageToAll = "Set 1 image for all subtitles";
        ApplySingleImageTooltip = "Select one background image for all subtitle lines (lyric / podcast mode)";
        AutoDistributeImages = "Auto distribute images from folder";
        AutoDistributeImagesTooltip = "Select a folder with images to automatically distribute them across subtitle segments";
        DefaultEffect = "Default effect:";
        ApplyEffect = "Apply";
        NoPreviewImage = "No background image assigned";
        EffectLabel = "Effect: {0}";
        CurrentConfig = "Current Video Configuration:";
        DetailedSettingsPrompt = "Video & Audio Options >>";
        StoryboardSegments = "Storyboard Subtitle Segments:";
        BackgroundX = "Background: {0}";
        NoMediaSelected = "(No image/video selected)";
        ChooseImage = "Choose image...";
        TargetSizeHint = "When target file size is enabled, video bitrate is calculated automatically to match the requested size.";
        OutputFile = "Output file:";
        ChangeOutput = "Change output...";
        StartVideoCreation = "Start Video Creation";
        Cancel = "Cancel";
        Canceling = "Canceling...";
        OpenFolder = "Open folder";
        PlayVideo = "Play video";
        ReadyToCreateVideo = "Ready to create video";
        InitializingPipeline = "Initializing GPU render pipeline...";
        ExportingAssSubtitles = "Exporting ASS subtitles...";
        RenderingSingleImageX = "Rendering single-image video with {0}...";
        RenderingSegmentsParallelX = "Rendering {0} video segments in parallel with {1}...";
        RenderingSegmentProgressX = "Rendering segment {0}/{1} with {2}...";
        ConcatenatingSegments = "Concatenating video segments...";
        MuxingAudioAndBurnInX = "Muxing audio and burning subtitles with {0}...";
        CompletedSuccessfullyX = "Video created successfully in {0}!";
        RenderCancelled = "Video creation cancelled.";
        FfmpegNotFound = "FFmpeg was not found. Please check FFmpeg configuration.";
        NoSegmentsToRender = "No subtitle segments to create video from.";
        PleaseChooseOutputFile = "Please specify an output video file path.";
        SingleImageAppliedX = "Applied '{0}' to all {1} segments.";
        FolderImagesDistributedX = "Distributed {0} images across {1} segments.";
        FolderNoImagesFound = "Selected folder contains no supported images (.jpg, .png, .webp).";
        EffectAppliedX = "Applied '{0}' effect to all segments.";
        EffectNone = "None / Fit";
        EffectZoomIn = "Ken Burns: Zoom In";
        EffectZoomOut = "Ken Burns: Zoom Out";
        EffectPanLeft = "Ken Burns: Pan Left to Right";
        EffectPanRight = "Ken Burns: Pan Right to Left";
        EffectBlurredBackground = "Blurred Background (9:16 / 16:9)";
        EffectVignette = "Vignette";
        EffectGrayscale = "Black & White";
        EffectVintageWarm = "Vintage Warm";
        CustomResolution = "Custom (Width x Height)...";
        TabTextToSpeech = "Text to Speech (TTS)";
        TtsEngine = "TTS Engine:";
        TtsVoice = "Voice:";
        TtsLanguage = "Language:";
        TtsSpeed = "Speed / Rate:";
        TtsPitch = "Pitch:";
        TtsTestVoice = "Test Voice";
        TtsGenerateForVideo = "Generate Speech & Set as Video Audio";
        TtsOpenFullTool = "Open Full Text-to-Speech Tool...";
        TtsGeneratingProgressX = "Synthesizing TTS line {0}/{1}...";
        TtsGeneratedSuccessX = "TTS audio generated and applied ({0} lines)!";
        TtsAutoApply = "Auto apply generated TTS audio to video";
        AudioSourceMode = "Audio source:";
        AudioSourceModeFile = "Audio file (Music/Recording)";
        AudioSourceModeTts = "AI Voiceover (Text to Speech)";
        AudioSourceModeMute = "No audio (Silent)";
        ConfigureTtsPrompt = "Configure Voice (TTS) >>";
        GenerateTtsNow = "Pre-generate TTS Audio";
        TtsAudioReady = "TTS voiceover ready: {0}";
        GeneratingTtsForVideo = "Synthesizing AI voiceover from subtitles...";
        ApplyTtsToVideo = "Apply Voiceover to Video";
        GenerateAndApplyToVideo = "Generate & Apply to Video";
        MediaLabel = "Media: {0}";
        MediaAppliedX = "Applied '{0}' to {1} segments with media '{2}'.";
        SelectedCountX = "{0} selected";
    }
}
