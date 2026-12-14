using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Events;

namespace Yontalane.Dialog
{
    /// <summary>
    /// Handles the processing and flow of dialog interactions, managing dialog lines, speakers, and responses.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Yontalane/Dialog/Dialog Processor")]
    public sealed class DialogProcessor : MonoBehaviour, IDialogResponder
    {
        #region Data Structures
        /// <summary>
        /// UnityEvent callback for when a new line of dialog begins.
        /// Parameters:
        ///   LineData: The data for the current dialog line.
        ///   Action&lt;string&gt;: A callback to continue the dialog, accepting a string parameter.
        ///   Func&lt;string, string&gt;: A function to process or modify a string value.
        /// </summary>
        [Serializable]
        private class LineCallback : UnityEvent<LineData, Action<string>, Func<string, string>> { }
        
        /// <summary>
        /// The current state of the active dialog.
        /// </summary>
        public struct DialogState
        {
            /// <summary>
            /// The name of the current node.
            /// </summary>
            public string nodeName;

            /// <summary>
            /// The level of the current node: the number of <c>#</c> before its name in the text format.
            /// </summary>
            public int level;
            
            /// <summary>
            /// The current NodeData.
            /// </summary>
            public NodeData nodeData;
            
            /// <summary>
            /// The line index within the current node.
            /// </summary>
            public int lineIndex;
            
            /// <summary>
            /// The name of the current active DialogAgent.
            /// </summary>
            public string speakerName;
            
            /// <summary>
            /// The total number of nodes within this dialog.
            /// </summary>
            public int nodeCount;
        }

        #endregion

        #region Delegates
        /// <summary>
        /// Delegate invoked when the dialog begins.
        /// </summary>
        public delegate void InitiateDialogDelegate();
        /// <summary>
        /// Delegate invoked when the dialog begins.
        /// </summary>
        public InitiateDialogDelegate OnInitiateDialog = null;

        /// <summary>
        /// Delegate invoked when the dialog ends.
        /// </summary>
        public delegate void ExitDialogDelegate();
        /// <summary>
        /// Delegate invoked when the dialog ends.
        /// </summary>
        public ExitDialogDelegate OnExitDialog = null;
        #endregion

        #region Private Fields
        private static DialogProcessor s_instance = null;
        private bool m_isActive = false;
        private NodeData m_nodeData = null;
        private int m_lineIndex = 0;
        private bool m_isQueryOpen = false;
        private readonly List<NodeData> m_nodeHistory = new();
        private UnityAction m_exitDialogCode = null;
        private Coroutine m_delayedExit = null;
        private readonly List<IDialogResponder> m_responders = new();
        private LineData m_tempLineData = null;
        private static bool s_isPaused = false;
        private Action m_pendingResume = null;
        #endregion

        #region Serialized Fields
        [Header("UI")]

        [Tooltip("The UI.")]
        [SerializeField]
        private GameObject m_dialogUI;

        [Header("Callbacks")]

        [Tooltip("Callback when dialog begins.")]
        [SerializeField]
        private UnityEvent m_initiateDialog = new();

        [Tooltip("Callback when dialog ends.")]
        [SerializeField]
        private UnityEvent m_exitDialog = new();

        [Tooltip("Callback when a new line of dialog begins.")]
        [SerializeField]
        private LineCallback m_initiateLine = new();

        [Header("Responders")]

        [Tooltip("Every DialogResponder that this DialogProcessor should check for keywords and function calls. Note that this field will accept any GameObject, but only objects that contain IDialogResponder will be used.")]
        [SerializeField]
        private GameObject[] m_dialogResponders = new GameObject[0];
        #endregion

        #region Public Properties
        /// <summary>
        /// Gets the singleton instance of the DialogProcessor.
        /// </summary>
        public static DialogProcessor Instance
        {
            get
            {
                if (s_instance == null) s_instance = FindAnyObjectByType<DialogProcessor>();
                return s_instance;
            }
        }

        /// <summary>
        /// Gets the current dialog agent associated with this dialog processor.
        /// </summary>
        public IDialogAgent DialogAgent { get; private set; } = null;

        /// <summary>
        /// Gets or sets the player's name for use in dialog.
        /// </summary>
        public static string PlayerName { get; set; } = "";

        /// <summary>
        /// Gets a value indicating whether the dialog processor is currently active.
        /// </summary>
        public static bool IsActive => Instance != null && Instance.m_isActive;

        /// <summary>
        /// Gets or sets whether dialog is paused. While paused, initiating a dialog or advancing to the next line
        /// is deferred until this is set back to false.
        /// This is internal; use the IsPaused property on your IDialogUI implementation (e.g. DialogUI) instead.
        /// </summary>
        internal static bool IsPaused
        {
            get => s_isPaused;
            set
            {
                if (s_isPaused == value)
                {
                    return;
                }

                s_isPaused = value;

                if (!value && Instance != null && Instance.m_pendingResume != null)
                {
                    Action pendingResume = Instance.m_pendingResume;
                    Instance.m_pendingResume = null;
                    pendingResume.Invoke();
                }
            }
        }
        #endregion

        #region Unity Lifecycle
        private void Start()
        {
            Component[] components;

            // Add all responders to the m_responders list
            foreach (GameObject gameObject in m_dialogResponders)
            {
                components = gameObject.GetComponents<Component>();
                foreach (Component component in components)
                {
                    if (component is IDialogResponder dialogResponder)
                    {
                        m_responders.Add(dialogResponder);
                    }
                }
            }
        }
        #endregion

        #region Public Methods
        /// <summary>
        /// Exits the dialog and triggers the appropriate callbacks. Does nothing when no dialog is running.
        /// </summary>
        public void KillDialog()
        {
            if (DialogAgent == null)
            {
                return;
            }

            ExitDialog();
        }

        /// <summary>
        /// Checks with the DialogProcessor and DialogAgent to see if the given word is a replaceable keyword. If so, returns the result.
        /// </summary>
        /// <param name="key">The word to check.</param>
        /// <param name="result">The result of the keyword.</param>
        /// <returns>True if the word is a replaceable keyword; otherwise, false.</returns>
        public bool GetKeyword(string key, out string result)
        {
            if (key.Equals("player") && !string.IsNullOrEmpty(PlayerName))
            {
                result = PlayerName;
                return true;
            }
            else if (key.Equals("self"))
            {
                result = DialogAgent.DisplayName;
                return true;
            }
            else if (DataStorage.TryGetValue(key, out result))
            {
                return true;
            }

            result = null;
            return false;
        }

        /// <summary>
        /// Checks if the given function name is a valid function that can be called. If so, calls the function and returns the result.
        /// </summary>
        /// <param name="call">The name of the function to call.</param>
        /// <param name="parameter">The parameter to pass to the function.</param>
        /// <param name="result">The result of the function call.</param>
        /// <returns>True if the function is valid and was called; otherwise, false.</returns>
        public bool DialogFunction(string call, string parameter, out string result)
        {
            switch (call)
            {
                case "DisableDialog":
                    DialogAgent.enabled = false;
                    result = null;
                    return true;

                case "Math":
                case "MathFloat":
                case "MathF":
                case "Mathf":
                    bool mathFloatSuccess = parameter.TryExecuteMathF(out float mathFloatResult);
                    result = mathFloatResult.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    return mathFloatSuccess;

                case "MathInt":
                case "MathI":
                case "Mathi":
                    bool mathIntSuccess = parameter.TryExecuteMathI(out int mathIntResult);
                    result = mathIntResult.ToString();
                    return mathIntSuccess;

                case "Compare":
                case "CompareFloat":
                case "CompareF":
                case "Comparef":
                    bool compareFloatSuccess = parameter.TryCompareMathF(out bool compareFloatResult);
                    result = compareFloatResult.ToString();
                    return compareFloatSuccess;

                case "CompareInt":
                case "CompareI":
                case "Comparei":
                    bool compareIntSuccess = parameter.TryCompareMathI(out bool compareIntResult);
                    result = compareIntResult.ToString();
                    return compareIntSuccess;
            }

            result = null;
            return false;
        }

        /// <summary>
        /// Aggregates inline image replacement information from the current dialog agent and all dialog responders.
        /// </summary>
        /// <param name="info">A list to which inline image replacement info will be added.</param>
        /// <returns>True if any responder added or modified inline image info; otherwise, false.</returns>
        public bool GetInlineImageInfo(List<InlineImageReplacementInfo> info)
        {
            bool changed = false;

            // The current agent is asked first, and skipped below if it is also in the list, so it isn't counted twice.
            if (DialogAgent != null)
            {
                changed = DialogAgent.GetInlineImageInfo(info);
            }

            foreach (IDialogResponder responder in m_responders)
            {
                if (ReferenceEquals(responder, DialogAgent)) continue;

                changed = responder.GetInlineImageInfo(info) || changed;
            }

            return changed;
        }

        /// <summary>
        /// Determines the speaker type based on the given speaker string.
        /// </summary>
        /// <param name="speaker">The speaker string to check.</param>
        /// <returns>The speaker type based on the speaker string.</returns>
        public static SpeakerType GetSpeakerType(string speaker)
        {
            if (speaker.Contains("player"))
            {
                return SpeakerType.Player;
            }

            if (speaker.Contains("self"))
            {
                return SpeakerType.Self;
            }

            return SpeakerType.Other;
        }

        /// <summary>
        /// Get the current state of the active dialog.
        /// </summary>
        /// <param name="state">The current state of the active dialog.</param>
        /// <param name="textLineOnly">If true, get the current or most recent line with text. If false, get the current line, even if it's purely functional.</param>
        /// <returns>Whether the current dialog state could be retrieved.</returns>
        public static bool TryGetDialogState(out DialogState state, bool textLineOnly = true)
        {
            if (Instance == null)
            {
                Debug.LogWarning($"{nameof(DialogProcessor)} could not be found.");
                state = default;
                return false;
            }
            
            if (!Instance.isActiveAndEnabled ||
                !Instance.m_isActive ||
                Instance.m_nodeData == null ||
                Instance.DialogAgent == null)
            {
                Debug.LogWarning($"{nameof(DialogProcessor)} is inactive or not initialized.");
                state = default;
                return false;
            }

            int lineIndex = textLineOnly
                ? GetTextLineIndex(Instance.m_nodeData, Instance.m_lineIndex)
                : Instance.m_lineIndex;

            state = new()
            {
                nodeName = Instance.m_nodeData.name,
                level = Instance.m_nodeData.Level,
                nodeData = Instance.m_nodeData,
                lineIndex = lineIndex,
                nodeCount = Instance.DialogAgent.Data.nodes.Length,
                speakerName = !string.IsNullOrEmpty(Instance.DialogAgent.DisplayName)
                    ? Instance.DialogAgent.DisplayName
                    : Instance.DialogAgent.name,
            };

            return lineIndex > -1;
        }

        /// <summary>
        /// Returns the most recent <see cref="LineData"/> with text starting with the given index and working back.
        /// (May include the initial index value.)
        /// </summary>
        /// <param name="nodeData">The <see cref="NodeData"/> whose lines we want to search.</param>
        /// <param name="lineIndex">The starting line index.</param>
        /// <returns>The most recent <see cref="LineData"/> with text.</returns>
        private static int GetTextLineIndex(NodeData nodeData, int lineIndex)
        {
            if (nodeData?.lines == null || lineIndex >= nodeData.lines.Length)
            {
                return -1;
            }

            while (lineIndex >= 0)
            {
                if (!string.IsNullOrEmpty(nodeData.lines[lineIndex].text))
                {
                    return lineIndex;
                }

                lineIndex--;
            }
            
            return lineIndex;
        }

        /// <summary>
        /// Set the current state of the active dialog.
        /// </summary>
        /// <param name="nodeName">The new node.</param>
        /// <param name="lineIndex">The new line number.</param>
        /// <returns>Whether the current dialog state can be set.</returns>
        public static bool TrySetDialogState(string nodeName, int lineIndex)
        {
            if (Instance == null)
            {
                Debug.LogWarning($"{nameof(DialogProcessor)} could not be found.");
                return false;
            }
            
            if (!Instance.isActiveAndEnabled ||
                !Instance.m_isActive ||
                Instance.DialogAgent == null)
            {
                Debug.LogWarning($"{nameof(DialogProcessor)} is inactive or not initialized.");
                return false;
            }

            if (!TryGetNode(Instance.DialogAgent.Data, nodeName, out NodeData nodeData))
            {
                Debug.LogWarning($"No NodeData with the name \"{nodeName}\" exists.");
                return false;
            }

            return TrySetDialogStateToNode(nodeData, lineIndex);
        }

        /// <summary>
        /// Jump the active dialog to a node that's already been found, passing through empty nodes.
        /// </summary>
        /// <param name="nodeData">The node, which must belong to the active agent's data.</param>
        /// <param name="lineIndex">The new line number.</param>
        /// <returns>Whether the node, or an empty node's next node with lines, has any lines.</returns>
        private static bool TrySetDialogStateToNode(NodeData nodeData, int lineIndex)
        {
            if (!HasLines(SkipEmptyNodes(Instance.DialogAgent.Data, nodeData)))
            {
                Debug.LogWarning($"The NodeData \"{nodeData.name}\" has no lines, and no node after it does.");
                return false;
            }

            Instance.EnterNode(nodeData, lineIndex);
            Instance.RunLine();
            return true;
        }

        /// <summary>
        /// Set the current state of the active dialog.
        /// </summary>
        /// <param name="lineIndex">The new line number within the currently active node.</param>
        /// <returns>Whether the current dialog state can be set.</returns>
        public static bool TrySetDialogState(int lineIndex)
        {
            if (Instance == null)
            {
                Debug.LogWarning($"{nameof(DialogProcessor)} could not be found.");
                return false;
            }
            
            if (!Instance.isActiveAndEnabled ||
                !Instance.m_isActive ||
                Instance.m_nodeData == null ||
                Instance.DialogAgent == null)
            {
                Debug.LogWarning($"{nameof(DialogProcessor)} is inactive or not initialized.");
                return false;
            }
            
            return TrySetDialogStateToNode(Instance.m_nodeData, lineIndex);
        }
        
        /// <summary>
        /// Set the current state of the active dialog.
        /// </summary>
        /// <param name="nodeData">The new node.</param>
        /// <param name="lineIndex">The new line number.</param>
        /// <returns>Whether the current dialog state can be set.</returns>
        public static bool TrySetDialogState(NodeData nodeData, int lineIndex) => TrySetDialogState(GetNodeAddress(nodeData.name, nodeData.Level), lineIndex);
        
        /// <summary>
        /// Set the current state of the active dialog.
        /// </summary>
        /// <param name="state">The new DialogState.</param>
        /// <returns>Whether the current dialog state can be set.</returns>
        public static bool TrySetDialogState(DialogState state) => TrySetDialogState(GetNodeAddress(state.nodeName, state.level), state.lineIndex);

        /// <summary>
        /// Set the current state of the active dialog.
        /// </summary>
        /// <param name="nodeName">The new node.</param>
        /// <param name="lineIndex">The new line number.</param>
        public static void SetDialogState(string nodeName, int lineIndex) => TrySetDialogState(nodeName, lineIndex);

        /// <summary>
        /// Set the current state of the active dialog.
        /// </summary>
        /// <param name="lineIndex">The new line number within the currently active node.</param>
        public static void SetDialogState(int lineIndex) => TrySetDialogState(lineIndex);

        /// <summary>
        /// Set the current state of the active dialog.
        /// </summary>
        /// <param name="nodeData">The new node.</param>
        /// <param name="lineIndex">The new line number.</param>
        public static void SetDialogState(NodeData nodeData, int lineIndex) => TrySetDialogState(nodeData, lineIndex);

        /// <summary>
        /// Set the current state of the active dialog.
        /// </summary>
        /// <param name="state">The new DialogState.</param>
        public static void SetDialogState(DialogState state) => TrySetDialogState(state);

        /// <summary>
        /// Jump the active dialog to the start of a node. A name with no leading <c>#</c> looks for a level-1 node
        /// (<c>#</c>) first, then a node of any level, fewest <c>#</c> first. A name with leading <c>#</c>
        /// (<c>"##Leave"</c> or <c>"## Leave"</c>) looks only at that level.
        /// </summary>
        /// <param name="nodeName">The node's name.</param>
        /// <returns>Whether the dialog jumped.</returns>
        public static bool TryJumpToNode(string nodeName) => TrySetDialogState(nodeName, 0);

        /// <summary>
        /// Jump the active dialog to the start of the node with this name at this level.
        /// </summary>
        /// <param name="nodeName">The node's name, without <c>#</c>.</param>
        /// <param name="level">The node's level: the number of <c>#</c> before its name. 0 or less behaves like <see cref="TryJumpToNode(string)"/>.</param>
        /// <returns>Whether the dialog jumped.</returns>
        public static bool TryJumpToNode(string nodeName, int level) => TrySetDialogState(GetNodeAddress(nodeName, level), 0);

        /// <summary>
        /// Get the node the dialog most recently entered, at any level. Still readable after the dialog exits,
        /// until the next dialog starts.
        /// </summary>
        /// <param name="nodeName">The node's name, without <c>#</c>.</param>
        /// <returns>Whether a dialog has entered a node.</returns>
        public static bool TryGetCurrentNode(out string nodeName) => TryGetCurrentNode(out nodeName, out _);

        /// <summary>
        /// Get the node the dialog most recently entered, at any level, and its level. Still readable after the
        /// dialog exits, until the next dialog starts.
        /// </summary>
        /// <param name="nodeName">The node's name, without <c>#</c>.</param>
        /// <param name="level">The node's level: the number of <c>#</c> before its name.</param>
        /// <returns>Whether a dialog has entered a node.</returns>
        public static bool TryGetCurrentNode(out string nodeName, out int level)
        {
            if (Instance == null || Instance.m_nodeHistory.Count == 0)
            {
                nodeName = null;
                level = 0;
                return false;
            }

            NodeData nodeData = Instance.m_nodeHistory[^1];
            nodeName = nodeData.name;
            level = nodeData.Level;
            return true;
        }

        /// <summary>
        /// Get the node at this level that the dialog most recently entered. Still readable after the dialog exits,
        /// until the next dialog starts.
        /// </summary>
        /// <param name="level">The level: the number of <c>#</c> before the node's name.</param>
        /// <param name="nodeName">The node's name, without <c>#</c>.</param>
        /// <returns>Whether the dialog has entered a node at this level.</returns>
        public static bool TryGetCurrentNode(int level, out string nodeName)
        {
            if (Instance != null)
            {
                for (int i = Instance.m_nodeHistory.Count - 1; i >= 0; i--)
                {
                    if (Instance.m_nodeHistory[i].Level == level)
                    {
                        nodeName = Instance.m_nodeHistory[i].name;
                        return true;
                    }
                }
            }

            nodeName = null;
            return false;
        }
        
        #endregion

        #region Internal Methods
        
        /// <summary>
        /// Initiates a dialog with the given DialogAgent and onExitDialog callback.
        /// </summary>
        /// <param name="dialogAgent">The DialogAgent to initiate the dialog with.</param>
        /// <param name="onExitDialog">The callback to invoke when the dialog exits.</param>
        internal static void InitiateDialog(IDialogAgent dialogAgent, UnityAction onExitDialog)
        {
            if (dialogAgent == null)
            {
                return;
            }

            if (Instance == null)
            {
                Debug.LogError($"{nameof(DialogProcessor)} could not be found.");
                return;
            }

            // If dialog is paused, defer initiating this dialog until IsPaused is set back to false.
            if (s_isPaused)
            {
                Instance.m_pendingResume = () => InitiateDialog(dialogAgent, onExitDialog);
                return;
            }

            NodeData nodeData = null;
            Instance.m_nodeHistory.Clear();

            if (TryGetNode(dialogAgent.Data, dialogAgent.Data.start, out NodeData startNodeData))
            {
                nodeData = startNodeData;
            }
            else if (dialogAgent.Data.nodes.Length > 0)
            {
                nodeData = dialogAgent.Data.nodes[0];
            }

            if (nodeData != null)
            {
                AddDialogCount(dialogAgent.ID);
                Instance.DialogAgent = dialogAgent;
                Instance.EnterNode(nodeData, 0);
                Instance.m_initiateDialog?.Invoke();
                Instance.OnInitiateDialog?.Invoke();
                Instance.m_isActive = true;
                Instance.StopDelayedExit();
                Instance.m_exitDialogCode = onExitDialog;
                Instance.RunLine();
            }
        }

        /// <summary>
        /// Initiates a dialog with the given DialogAgent and no onExitDialog callback.
        /// </summary>
        /// <param name="dialogAgent">The DialogAgent to initiate the dialog with.</param>
        internal static void InitiateDialog(IDialogAgent dialogAgent) => InitiateDialog(dialogAgent, null);

        /// <summary>
        /// Initiates a dialog with the given DialogAgent and onExitDialog callback.
        /// </summary>
        /// <param name="dialogAgent">The DialogAgent to initiate the dialog with.</param>
        /// <param name="nodeName">The node to start at.</param>
        /// <param name="lineIndex">The line number to start at.</param>
        /// <param name="onExitDialog">The callback to invoke when the dialog exits.</param>
        internal static void InitiateDialogAt(IDialogAgent dialogAgent, string nodeName, int lineIndex, UnityAction onExitDialog)
        {
            if (dialogAgent == null)
            {
                return;
            }

            if (Instance == null)
            {
                Debug.LogError($"{nameof(DialogProcessor)} could not be found.");
                return;
            }

            // If dialog is paused, defer initiating this dialog until IsPaused is set back to false.
            if (s_isPaused)
            {
                Instance.m_pendingResume = () => InitiateDialogAt(dialogAgent, nodeName, lineIndex, onExitDialog);
                return;
            }

            if (TryGetNode(dialogAgent.Data, nodeName, out NodeData nodeData) && HasLines(SkipEmptyNodes(dialogAgent.Data, nodeData)))
            {
                // Successfully loaded node and line.
            }
            else if (TryGetNode(dialogAgent.Data, dialogAgent.Data.start, out NodeData startNodeData))
            {
                Debug.LogWarning($"No NodeData with the name \"{nodeName}\" exists.");
                nodeData = startNodeData;
            }
            else if (dialogAgent.Data.nodes.Length > 0)
            {
                Debug.LogWarning($"No NodeData with the name \"{nodeName}\" exists.");
                nodeData = dialogAgent.Data.nodes[0];
            }
            
            Instance.m_nodeHistory.Clear();

            if (nodeData != null)
            {
                AddDialogCount(dialogAgent.ID);
                Instance.DialogAgent = dialogAgent;
                Instance.EnterNode(nodeData, lineIndex);
                Instance.m_initiateDialog?.Invoke();
                Instance.OnInitiateDialog?.Invoke();
                Instance.m_isActive = true;
                Instance.StopDelayedExit();
                Instance.m_exitDialogCode = onExitDialog;
                Instance.RunLine();
            }
        }

        /// <summary>
        /// Initiates a dialog with the given DialogAgent and no onExitDialog callback.
        /// </summary>
        /// <param name="dialogAgent">The DialogAgent to initiate the dialog with.</param>
        /// <param name="nodeName">The node to start at.</param>
        /// <param name="lineIndex">The line number to start at.</param>
        internal static void InitiateDialogAt(IDialogAgent dialogAgent, string nodeName, int lineIndex) => InitiateDialogAt(dialogAgent, nodeName, lineIndex, null);
        
        #endregion

        #region Private Methods
        /// <summary>
        /// Attempts to retrieve the dialog UI component implementing <see cref="IDialogUI"/>.
        /// Checks if the cached dialog UI object exists and contains the required component.
        /// If not, tries to get the component from the current GameObject and caches it if found.
        /// </summary>
        /// <param name="ui">The found <see cref="IDialogUI"/> component, or null if not found.</param>
        /// <returns>True if the dialog UI component was found; otherwise, false.</returns>
        private bool TryGetDialogUI(out IDialogUI ui)
        {
            // Check if the cached dialog UI GameObject exists and contains the required IDialogUI component.
            if (m_dialogUI != null && m_dialogUI.TryGetComponent(out ui))
            {
                return true;
            }

            // Attempt to get the IDialogUI component from the current GameObject and cache it if found.
            if (TryGetComponent(out ui))
            {
                m_dialogUI = gameObject;
                return true;
            }

            // Return false if the IDialogUI component could not be found.
            return false;
        }

        /// <summary>
        /// Replaces the inline text in the given string with the appropriate keyword or function result.
        /// </summary>
        /// <param name="text">The string containing inline text to be replaced.</param>
        /// <returns>The modified string with inline text replaced by keyword or function results.</returns>
        private string ReplaceInlineText(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            while (true)
            {
                int leftIndex = text.IndexOf("<<");
                int rightIndex = text.IndexOf(">>");

                if (leftIndex >= 0 && rightIndex > leftIndex)
                {
                    string beforeLeft = text[..leftIndex];
                    string interior = text.Substring(leftIndex + 2, rightIndex - leftIndex - 2);
                    string afterRight = rightIndex < text.Length - 2 ? text[(rightIndex + 2)..] : "";
                    if (GetKeyword(interior, out string dialogProcessorResult))
                    {
                        interior = dialogProcessorResult;
                    }
                    else if (DialogAgent.GetKeyword(interior, out string dialogAgentResult))
                    {
                        interior = dialogAgentResult;
                    }
                    else
                    {
                        for (int i = 0; i < m_responders.Count; i++)
                        {
                            if (m_responders[i].GetKeyword(interior, out string keywordTargetResult))
                            {
                                interior = keywordTargetResult;
                                break;
                            }
                        }
                    }
                    text = beforeLeft + interior + afterRight;
                }
                else
                {
                    break;
                }
            }

            return text;
        }

        /// <summary>
        /// Calls a function on the DialogProcessor, DialogAgent, and all responders.
        /// </summary>
        /// <param name="functionName">The name of the function to call.</param>
        private void CallFunction(string functionName)
        {
            if (string.IsNullOrEmpty(functionName)) return;

            string parameter = "";
            int indexOf = functionName.IndexOf("::");
            if (indexOf >= 0)
            {
                parameter = functionName[(indexOf + 2)..];
                functionName = functionName[..indexOf];
                if (!string.IsNullOrEmpty(parameter))
                {
                    parameter = ReplaceInlineText(parameter);
                }
            }

            DialogFunction(functionName, parameter, out _);
            DialogAgent.DialogFunction(functionName, parameter, out _);
            foreach (IDialogResponder dialogResponder in m_responders)
            {
                if (dialogResponder != DialogAgent)
                {
                    dialogResponder.DialogFunction(functionName, parameter, out _);
                }
            }
        }

        /// <summary>
        /// Checks if a line builder function is defined and attempts to retrieve the resulting LineData.
        /// Searches the DialogProcessor, DialogAgent, and all responders for a matching line builder function.
        /// </summary>
        /// <param name="lineBuilderFunction">The name of the line builder function to check.</param>
        /// <param name="lineData">The resulting LineData if the function is found and executed.</param>
        /// <returns>True if a line builder function was found and executed; otherwise, false.</returns>
        private bool CheckLineBuilderFunction(string lineBuilderFunction, LineData lineData)
        {
            // Check if the lineBuilderFunction string is null or empty; if so, return false.
            if (string.IsNullOrEmpty(lineBuilderFunction))
            {
                return false;
            }

            // Attempt to get the LineData from this DialogProcessor instance.
            if (GetLineDataBuilderResult(lineBuilderFunction, lineData))
            {
                return true;
            }

            // Attempt to get the LineData from the DialogAgent.
            if (DialogAgent.GetLineDataBuilderResult(lineBuilderFunction, lineData))
            {
                return true;
            }

            // Iterate through all responders except the DialogAgent to find a matching line builder function.
            foreach (IDialogResponder dialogResponder in m_responders)
            {
                if (dialogResponder == DialogAgent)
                {
                    continue;
                }

                // Attempt to get the LineData from the current responder.
                if (dialogResponder.GetLineDataBuilderResult(lineBuilderFunction, lineData))
                {
                    return true;
                }
            }

            // If no matching line builder function was found, return false.
            return false;
        }

        /// <summary>
        /// Advances the line to the next line if the current line is an if statement.
        /// </summary>
        /// <param name="link">The link to the next line.</param>
        private void AdvanceLine(string link)
        {
            if (m_nodeData == null)
            {
                return;
            }

            if (!string.IsNullOrEmpty(link) && TryGetNode(DialogAgent.Data, link, out NodeData linkedNodeDataFromResponse))
            {
                EnterNode(linkedNodeDataFromResponse, 0);
            }
            else if (m_lineIndex >= 0 && m_lineIndex < m_nodeData.lines.Length && !string.IsNullOrEmpty(m_nodeData.lines[m_lineIndex].link) && TryGetNode(DialogAgent.Data, m_nodeData.lines[m_lineIndex].link, out NodeData linkedNodeDataFromEmbed))
            {
                EnterNode(linkedNodeDataFromEmbed, 0);
            }
            else
            {
                m_lineIndex++;
            }

            RunLine();
        }

        /// <summary>
        /// Checks if the current line is an if statement that evaluates a variable.
        /// </summary>
        /// <param name="lineData">The line data containing the if statement and variable.</param>
        /// <param name="result">The result of the variable evaluation.</param>
        /// <returns>True if the line is an if statement that evaluates a variable; otherwise, false.</returns>
        private bool CheckVar(LineData lineData, out bool result)
        {
            result = false;

            if (!string.IsNullOrEmpty(lineData.ifVar))
            {
                string[] parts = lineData.ifVar.Split('=');
                if (parts.Length == 2 && DataStorage.TryGetValue(parts[0], out string value))
                {
                    result = parts[1].Equals(value);
                }
                return true;
            }

            return false;
        }

        /// <summary>
        /// Checks if the current line is an if statement that evaluates a function.
        /// </summary>
        /// <param name="lineData">The line data containing the if statement and function.</param>
        /// <param name="result">The result of the function evaluation.</param>
        /// <returns>True if the line is an if statement that evaluates a function; otherwise, false.</returns>
        private bool CheckFunction(LineData lineData, out bool result)
        {
            // Check if the ifFunction field is null or empty; if so, this line does not evaluate a function.
            if (string.IsNullOrEmpty(lineData.ifFunction))
            {
                result = false;
                return false;
            }

            int colonsIndex = lineData.ifFunction.IndexOf("::");
            int equalsIndex = lineData.ifFunction.LastIndexOf("=");

            string functionName = null;
            string parameter = null;
            string desiredResult = null;

            // Parse the ifFunction string to extract functionName, parameter, and desiredResult.
            if (colonsIndex >= 0 && equalsIndex > colonsIndex && equalsIndex < lineData.ifFunction.Length - 1)
            {
                functionName = lineData.ifFunction[..colonsIndex];
                parameter = lineData.ifFunction.Substring(colonsIndex + 2, equalsIndex - colonsIndex - 2);
                desiredResult = lineData.ifFunction[(equalsIndex + 1)..];
            }
            else if (colonsIndex >= 0 && equalsIndex == -1)
            {
                functionName = lineData.ifFunction[..colonsIndex];
                parameter = lineData.ifFunction[(colonsIndex + 2)..];
            }
            else if (colonsIndex == -1 && equalsIndex >= 0 && equalsIndex < lineData.ifFunction.Length - 1)
            {
                functionName = lineData.ifFunction[..equalsIndex];
                desiredResult = lineData.ifFunction[(equalsIndex + 1)..];
            }
            else if (colonsIndex == -1 && equalsIndex == -1)
            {
                functionName = lineData.ifFunction;
            }

            // Replace inline text in parameter and desiredResult, and normalize desiredResult to lowercase for comparison
            if (!string.IsNullOrEmpty(parameter))
            {
                parameter = ReplaceInlineText(parameter);
            }

            if (!string.IsNullOrEmpty(desiredResult))
            {
                desiredResult = ReplaceInlineText(desiredResult);
            }

            desiredResult = !string.IsNullOrEmpty(desiredResult) ? desiredResult.ToLower() : string.Empty;

            // Check if functionName is not null or empty, then attempt to evaluate the function on DialogProcessor, DialogAgent, and all responders.
            if (!string.IsNullOrEmpty(functionName))
            {
                if (DialogFunction(functionName, parameter, out string dialogProcessorResult))
                {
                    dialogProcessorResult = !string.IsNullOrEmpty(dialogProcessorResult) ? dialogProcessorResult.ToLower() : string.Empty;
                    result = desiredResult.Equals(dialogProcessorResult);
                    return true;
                }
                else if (DialogAgent.DialogFunction(functionName, parameter, out string dialogAgentResult))
                {
                    dialogAgentResult = !string.IsNullOrEmpty(dialogAgentResult) ? dialogAgentResult.ToLower() : string.Empty;
                    result = desiredResult.Equals(dialogAgentResult);
                    return true;
                }
                else
                {
                    foreach (IDialogResponder dialogResponder in m_responders)
                    {
                        if (dialogResponder.DialogFunction(functionName, parameter, out string dialogResponderResult))
                        {
                            dialogResponderResult = !string.IsNullOrEmpty(dialogResponderResult) ? dialogResponderResult.ToLower() : string.Empty;
                            result = desiredResult.Equals(dialogResponderResult);
                            return true;
                        }
                    }
                }
            }

            result = false;
            return true;
        }

        /// <summary>
        /// Checks if the current line is a query dialog.
        /// </summary>
        /// <param name="lineData">The line data containing the query data.</param>
        /// <returns>True if the line is a query dialog; otherwise, false.</returns>
        private bool CheckQuery(LineData lineData)
        {
            QueryData queryData = lineData.query;

            // Check if the queryData is valid, has non-empty text, and contains at least one response
            if (queryData != null && !string.IsNullOrEmpty(queryData.text) && queryData.responses != null && queryData.responses.Length > 0)
            {
                string[] responses = new string[queryData.responses.Length];

                // Loop through each response in queryData.responses and replace the inline text with the appropriate keyword or function result
                for (int i = 0; i < queryData.responses.Length; i++)
                {
                    responses[i] = ReplaceInlineText(queryData.responses[i].text);
                }

                // Initialize the query UI with the description and responses, and set the OnQueryResponse callback
                string description = !string.IsNullOrEmpty(queryData.description) ? queryData.description : string.Empty;
                // A query this processor left open (a dialog restarted without exiting) gives way to the new one.
                if (m_isQueryOpen)
                {
                    Query.QueryProcessor.Cancel();
                }

                // QueryProcessor refuses a query while another is open, so only a query it accepts is this dialog's to cancel.
                m_isQueryOpen = !Query.QueryProcessor.IsOpen;
                Query.QueryProcessor.InitiateWithDescription(string.Empty, ReplaceInlineText(queryData.text), ReplaceInlineText(description), responses, queryData.initialSelection, OnQueryResponse);
                return true;
            }

            return false;
        }

        /// <summary>
        /// Handles the response from a query dialog.
        /// </summary>
        /// <param name="response">The chosen response. Its index matches the query line's responses, which are passed in order.</param>
        private void OnQueryResponse(Query.QueryEventData response)
        {
            m_isQueryOpen = false;

            if (m_nodeData == null || m_nodeData.lines == null || m_lineIndex < 0 || m_lineIndex >= m_nodeData.lines.Length)
            {
                Debug.LogWarning($"Can't get line index {m_lineIndex} when nodeData.lines = {(m_nodeData is { lines: not null } ? m_nodeData.lines.Length : "null")}.");
                return;
            }
            
            // The index, not the text, so two responses with the same text each follow their own link.
            QueryData queryData = m_nodeData.lines[m_lineIndex].query;
            if (response.chosenIndex >= 0 && response.chosenIndex < queryData.responses.Length)
            {
                AdvanceLine(queryData.responses[response.chosenIndex].link);
            }
        }

        /// <summary>
        /// Checks if the dialog count meets the specified condition.
        /// </summary>
        /// <param name="lineData">The line data containing the dialog count condition.</param>
        /// <param name="result">The result of the dialog count check.</param>
        /// <returns>True if the dialog count condition is met; otherwise, false.</returns>
        private bool CheckDialogCount(LineData lineData, out bool result)
        {
            result = false;

            if (string.IsNullOrEmpty(lineData.ifDialogCount)) return false;

            // The operator is one or two characters; a two-character one is tried first.
            string condition = lineData.ifDialogCount;
            int operatorLength = condition.Length >= 2 && condition[1] == '=' && condition[0] is '<' or '>' or '!' or '=' ? 2 : 1;
            string leftSide = condition[..operatorLength];
            string rightSide = condition[operatorLength..];

            if (int.TryParse(rightSide, out int intValue))
            {
                int count = GetDialogCount(DialogAgent.ID);
                switch (leftSide)
                {
                    case "<":
                        result = count < intValue;
                        return true;
                    case "<=":
                        result = count <= intValue;
                        return true;
                    case ">":
                        result = count > intValue;
                        return true;
                    case ">=":
                        result = count >= intValue;
                        return true;
                    case "=":
                    case "==":
                        result = count == intValue;
                        return true;
                    case "!=":
                        result = count != intValue;
                        return true;
                }
            }

            // An unparsable test is a false test: the line is still an ifDialogCount line, so its link doesn't run.
            Debug.LogWarning($"DialogProcessor: can't read the dialog count test \"{condition}\" (an operator <, <=, >, >=, =, == or != and a whole number); treating it as false.");
            return true;
        }

        /// <summary>
        /// Attempts to set the dialog count based on the setDialogCount property of the given line data.
        /// </summary>
        /// <param name="lineData">The line data containing the setDialogCount instruction.</param>
        /// <returns>True if the dialog count was successfully set; otherwise, false.</returns>
        private bool TrySetDialogCount(LineData lineData)
        {
            if (string.IsNullOrEmpty(lineData.setDialogCount))
            {
                return false;
            }

            if (!int.TryParse(lineData.setDialogCount, out int value))
            {
                return false;
            }

            SetDialogCount(DialogAgent.ID, value);

            return true;
        }

        /// <summary>
        /// Attempts to add to the dialog count based on the addDialogCount property of the given line data.
        /// </summary>
        /// <param name="lineData">The line data containing the addDialogCount instruction.</param>
        /// <returns>True if the dialog count was successfully added; otherwise, false.</returns>
        private bool TryAddDialogCount(LineData lineData)
        {
            if (string.IsNullOrEmpty(lineData.addDialogCount))
            {
                return false;
            }

            if (!int.TryParse(lineData.addDialogCount, out int value))
            {
                return false;
            }

            int currentCount = GetDialogCount(DialogAgent.ID);

            SetDialogCount(DialogAgent.ID, currentCount + value);

            return true;
        }

        /// <summary>
        /// Advances to the next line if the current line is an if statement.
        /// </summary>
        private void PassOverIf()
        {
            m_lineIndex++;

            if (m_lineIndex >= m_nodeData.lines.Length)
            {
                RunLine();
            }
            else if (m_nodeData.lines[m_lineIndex].elseIf || m_nodeData.lines[m_lineIndex].endIf)
            {
                AdvanceLine(null);
            }
            else
            {
                PassOverIf();
            }
        }

        /// <summary>
        /// Exits the dialog and triggers the appropriate callbacks.
        /// </summary>
        private void ExitDialog()
        {
            // Take the callback first, so it runs once, and a conversation the exit events or the callback start keeps its own.
            UnityAction exitDialogCode = m_exitDialogCode;
            m_exitDialogCode = null;

            // A dialog that ends while its query is open (KillDialog) cancels the query, so it doesn't block the next one.
            if (m_isQueryOpen)
            {
                m_isQueryOpen = false;
                Query.QueryProcessor.Cancel();
            }

            DialogAgent = null;
            m_nodeData = null;
            m_lineIndex = 0;
            StopDelayedExit();
            if (gameObject.activeSelf)
            {
                m_delayedExit = StartCoroutine(DelayedExit());
            }
            if (TryGetDialogUI(out IDialogUI ui))
            {
                ui.Close();
            }

            m_exitDialog?.Invoke();
            OnExitDialog?.Invoke();
            exitDialogCode?.Invoke();
        }

        /// <summary>
        /// Stops the previous exit's delayed IsActive reset, so it can't mark a newer conversation inactive.
        /// </summary>
        private void StopDelayedExit()
        {
            if (m_delayedExit != null)
            {
                StopCoroutine(m_delayedExit);
                m_delayedExit = null;
            }
        }

        /// <summary>
        /// Delays the exit of the dialog by 0.15 seconds to ensure the dialog UI is closed.
        /// </summary>
        /// <returns>An IEnumerator that waits for 0.15 seconds before setting the dialog inactive.</returns>
        private IEnumerator DelayedExit()
        {
            yield return new WaitForSecondsRealtime(0.15f);
            m_isActive = false;
            m_delayedExit = null;
        }

        /// <summary>
        /// Sets a variable in the DataStorage based on the provided VarData.
        /// </summary>
        /// <param name="varData">The variable data containing key and value.</param>
        private void SetVar(VarData varData)
        {
            if (!string.IsNullOrEmpty(varData.key))
            {
                DataStorage.SetValue(varData.key, varData.value);
            }
        }

        /// <summary>
        /// Processes the current line of dialog, handling conditions, queries, and other logic.
        /// </summary>
        private void RunLine()
        {
            // If dialog is paused, defer running this line until IsPaused is set back to false.
            if (s_isPaused)
            {
                m_pendingResume = RunLine;
                return;
            }

            // If the temp line data is not null, display that, then set it to null and exit early.
            if (m_tempLineData != null)
            {
                if (TryGetDialogUI(out IDialogUI ui))
                {
                    ui.Initiate(m_tempLineData, AdvanceLine, ReplaceInlineText);
                }
                else
                {
                    Debug.LogError($"{nameof(DialogProcessor)} \"{name}\" is missing the required {nameof(IDialogUI)}.");
                    return;
                }

                m_initiateLine?.Invoke(m_tempLineData, AdvanceLine, ReplaceInlineText);

                m_tempLineData = null;

                return;
            }

            // Check if the current line index is out of bounds; if so, exit the dialog.
            if (m_lineIndex < 0 || m_lineIndex >= m_nodeData.lines.Length)
            {
                ExitDialog();
                return;
            }

            // Set the variable in the DataStorage based on the setVar field of the current line.
            SetVar(m_nodeData.lines[m_lineIndex].setVar);

            // Set the dialog count based on the setDialogCount field of the current line.
            _ = TrySetDialogCount(m_nodeData.lines[m_lineIndex]);

            // Add to the dialog count based on the addDialogCount field of the current line.
            _ = TryAddDialogCount(m_nodeData.lines[m_lineIndex]);

            // Call the function on the current line.
            CallFunction(m_nodeData.lines[m_lineIndex].callFunction);

            // Check if the current line is a line-builder function.
            m_tempLineData = m_nodeData.lines[m_lineIndex].GetClone();
            m_tempLineData.lineBuilderFunction = string.Empty;
            if (CheckLineBuilderFunction(m_nodeData.lines[m_lineIndex].lineBuilderFunction, m_tempLineData))
            {
                AdvanceLine(null);
                return;
            }
            m_tempLineData = null;

            // Check if the current line is an if statement that evaluates a variable.
            if (CheckVar(m_nodeData.lines[m_lineIndex], out bool varResult))
            {
                if (varResult)
                {
                    AdvanceLine(null);
                }
                else
                {
                    PassOverIf();
                }

                return;
            }
            // Check if the current line is an if statement that evaluates a function.
            else if (CheckFunction(m_nodeData.lines[m_lineIndex], out bool funcResult))
            {
                if (funcResult)
                {
                    AdvanceLine(null);
                }
                else
                {
                    PassOverIf();
                }

                return;
            }
            // Check if the current line is a query dialog.
            else if (CheckQuery(m_nodeData.lines[m_lineIndex]))
            {

            }
            // Check if the dialog count meets the specified condition.
            else if (CheckDialogCount(m_nodeData.lines[m_lineIndex], out bool dialogResult))
            {
                if (dialogResult)
                {
                    AdvanceLine(null);
                }
                else
                {
                    PassOverIf();
                }

                return;
            }
            // Check if the current line is an else if statement.
            else if (m_nodeData.lines[m_lineIndex].elseIf)
            {
                PassOverIf();
                return;
            }
            // Check if the current line is an end if statement.
            else if (m_nodeData.lines[m_lineIndex].endIf)
            {
                AdvanceLine(null);
                return;
            }
            // Check if the current line is an exit statement.
            else if (m_nodeData.lines[m_lineIndex].exit)
            {
                ExitDialog();
                return;
            }
            // Check if the current line is empty.
            else if (string.IsNullOrEmpty(m_nodeData.lines[m_lineIndex].speaker) && string.IsNullOrEmpty(m_nodeData.lines[m_lineIndex].text))
            {
                AdvanceLine(null);
                return;
            }
            // If the current line is not an if statement, query dialog, dialog count, else if, end if, empty, exit, or set var, call the DialogUI.Instance.Initiate method to initiate the line.
            else
            {
                if (TryGetDialogUI(out IDialogUI ui))
                {
                    ui.Initiate(m_nodeData.lines[m_lineIndex], AdvanceLine, ReplaceInlineText);
                }
                else
                {
                    Debug.LogError($"{nameof(DialogProcessor)} \"{name}\" is missing the required {nameof(IDialogUI)}.");
                    return;
                }

                m_initiateLine?.Invoke(m_nodeData.lines[m_lineIndex], AdvanceLine, ReplaceInlineText);
            }
        }

        /// <summary>
        /// Increments the dialog count for a given ID and stores it in the DataStorage.
        /// </summary>
        /// <param name="id">The unique identifier for the dialog.</param>
        private static void AddDialogCount(string id)
        {
            if (DataStorage.TryGetValue(id, out string value))
            {
                if (int.TryParse(value, out int result))
                {
                    DataStorage.SetValue(id, (++result).ToString());
                }
            }
            else
            {
                DataStorage.Add(id, "1");
            }
        }

        /// <summary>
        /// Retrieves the number of times a dialog with the specified ID has been initiated.
        /// </summary>
        /// <param name="id">The unique identifier for the dialog.</param>
        /// <returns>The count of dialog initiations for the given ID, or 0 if none exist.</returns>
        private static int GetDialogCount(string id)
        {
            if (DataStorage.TryGetValue(id, out string value) && int.TryParse(value, out int result))
            {
                return result;
            }

            return 0;
        }

        /// <summary>
        /// Assigns a new value to the number of times a dialog with the specified ID has been initiated.
        /// </summary>
        /// <param name="id">The unique identifier for the dialog.</param>
        /// <param name="value">The new value for the dialog count.</param>
        private static void SetDialogCount(string id, int value)
        {
            DataStorage.SetValue(id, value.ToString());
        }

        /// <summary>
        /// Attempts to find a node by its address in the given DialogData. Leading <c>#</c> in the address give the
        /// level, and only a node at that level matches. With none, a level-1 node matches first, then a node of
        /// any level, fewest <c>#</c> first. Within a level, the first match in the file wins.
        /// </summary>
        /// <param name="dialogData">The dialog data containing nodes.</param>
        /// <param name="address">The node's name, with any leading <c>#</c>.</param>
        /// <param name="nodeData">The found node, if any.</param>
        /// <returns>True if a node is found; otherwise, false.</returns>
        private static bool TryGetNode(DialogData dialogData, string address, out NodeData nodeData)
        {
            nodeData = null;

            if (dialogData?.nodes == null || address == null)
            {
                return false;
            }

            address = address.Trim();
            int level = 0;
            while (level < address.Length && address[level] == '#')
            {
                level++;
            }
            string name = address[level..].TrimStart();

            foreach (NodeData nd in dialogData.nodes)
            {
                if (!nd.name.Equals(name))
                {
                    continue;
                }

                if (nd.Level == (level > 0 ? level : 1))
                {
                    nodeData = nd;
                    return true;
                }

                if (level == 0 && (nodeData == null || nd.Level < nodeData.Level))
                {
                    nodeData = nd;
                }
            }

            return nodeData != null;
        }

        /// <summary>
        /// The address of a node with this name at this level: the name with <paramref name="level"/> <c>#</c> before it,
        /// or the bare name if the level is 0 or less.
        /// </summary>
        internal static string GetNodeAddress(string nodeName, int level) => level > 0 ? new string('#', level) + nodeName : nodeName;

        private static bool HasLines(NodeData nodeData) => nodeData?.lines is { Length: > 0 };

        /// <summary>
        /// The node itself if it has lines; otherwise the first node after it in the file that does, or the last node.
        /// </summary>
        private static NodeData SkipEmptyNodes(DialogData dialogData, NodeData nodeData)
        {
            int index = Array.IndexOf(dialogData.nodes, nodeData);
            while (!HasLines(nodeData) && index > -1 && index + 1 < dialogData.nodes.Length)
            {
                nodeData = dialogData.nodes[++index];
            }
            return nodeData;
        }

        /// <summary>
        /// Make a node current and record it in the node history. An empty node passes through to the next node in
        /// the file, as many times as needed, and every node passed is recorded. The line index is clamped to the
        /// node's lines, and is 0 if the dialog passed through to another node.
        /// </summary>
        /// <param name="nodeData">The node, which should belong to the active agent's data.</param>
        /// <param name="lineIndex">The line to start at.</param>
        private void EnterNode(NodeData nodeData, int lineIndex)
        {
            NodeData[] nodes = DialogAgent.Data.nodes;
            int index = Array.IndexOf(nodes, nodeData);
            m_nodeHistory.Add(nodeData);

            while (!HasLines(nodeData) && index > -1 && index + 1 < nodes.Length)
            {
                nodeData = nodes[++index];
                m_nodeHistory.Add(nodeData);
                lineIndex = 0;
            }

            m_nodeData = nodeData;
            int lineCount = nodeData.lines?.Length ?? 0;
            m_lineIndex = lineIndex <= 0 || lineCount == 0 ? 0 : lineIndex >= lineCount ? lineCount - 1 : lineIndex;
        }

        /// <summary>
        /// Invokes the line builder event to construct or modify a LineData object for a given dialog line.
        /// </summary>
        /// <param name="call">The text of the dialog line to process.</param>
        /// <param name="lineData">The resulting LineData object after processing.</param>
        /// <returns>True if the line builder was invoked; otherwise, false.</returns>
        public bool GetLineDataBuilderResult(string _, LineData _1) => false;
        #endregion
    }
}