using System;
using UnityEngine;
using UnityEngine.Events;

namespace Yontalane.Query
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Yontalane/Query/Query Processor")]
    public class QueryProcessor : Singleton<QueryProcessor>
    {
        [Serializable]
        public class QueryEventHandler : UnityEvent<QueryEventData> { }
        
        private Action<QueryEventData> m_callback;
        private Action<QueryEventData> m_selectCallback;
        private QueryEventData m_openQuery;
        private bool m_isOpen;

        [Header(("UI"))]
        
        [Tooltip("A game object containing a Query UI.")]
        [SerializeField]
        private GameObject m_queryUI;

        [Header("Callbacks")]

        [Tooltip("An action that is invoked when a query is opened.")]
        [SerializeField]
        private QueryEventHandler m_onQueryStart;
        
        [Tooltip("An action that is invoked when the selected button changes in a query.")]
        [SerializeField]
        private QueryEventHandler m_onQueryChangeSelection;
        
        [Tooltip("An action that is invoked when a query is closed.")]
        [SerializeField]
        private QueryEventHandler m_onQueryEnd;
        
        /// <summary>
        /// The active query's unique ID.
        /// </summary>
        public string Id { get; private set; } = string.Empty;

        /// <summary>
        /// Whether a query is open: started and not yet answered or canceled. While one is open, starting another is refused.
        /// </summary>
        public static bool IsOpen => Instance != null && Instance.m_isOpen;

        /// <summary>
        /// End the open query without an answer: raises On Query End with an empty chosen response and drops the query's callbacks, which never fire.
        /// Call this when the query's UI is closed without a response. It doesn't close the UI itself.
        /// </summary>
        public static void Cancel()
        {
            if (!IsOpen)
            {
                return;
            }

            QueryEventData output = Instance.m_openQuery;
            Instance.EndQuery();
            Instance.m_onQueryEnd?.Invoke(output);
        }

        private Action<QueryEventData> EndQuery()
        {
            Action<QueryEventData> callback = m_callback;
            m_isOpen = false;
            m_callback = null;
            m_selectCallback = null;
            return callback;
        }

        public void Callback(QueryEventData data)
        {
            // An answer to a query that's already answered or canceled is ignored.
            if (!m_isOpen)
            {
                return;
            }

            QueryEventData output = new()
            {
                queryId = Id,
                prompt = data.prompt,
                description = data.description,
                responses = data.responses,
                chosenResponse = data.chosenResponse,
                chosenIndex = ResolveIndex(data),
            };

            // Close before the callback, which may open the next query.
            Action<QueryEventData> callback = EndQuery();

            // End before the callback: the callback may open the next query, whose Start must follow this End.
            m_onQueryEnd?.Invoke(output);
            callback?.Invoke(output);
        }

        public void SelectCallback(QueryEventData data)
        {
            if (!m_isOpen)
            {
                return;
            }

            QueryEventData output = new()
            {
                queryId = Id,
                prompt = data.prompt,
                description = data.description,
                responses = data.responses,
                chosenResponse = data.chosenResponse,
                chosenIndex = ResolveIndex(data),
            };
            
            m_selectCallback?.Invoke(output);
            m_onQueryChangeSelection?.Invoke(output);
        }

        /// <summary>
        /// The chosen response's index. A UI that fills in chosenIndex is trusted when the index names a response with the chosen text;
        /// otherwise, as for a UI written before the field existed, which leaves it 0, the index is the first response with that text.
        /// If no response has that text, an index in range is kept, and anything else is -1.
        /// </summary>
        private static int ResolveIndex(QueryEventData data)
        {
            if (data.responses == null)
            {
                return -1;
            }

            bool inRange = data.chosenIndex >= 0 && data.chosenIndex < data.responses.Length;
            if (inRange && data.responses[data.chosenIndex] == data.chosenResponse)
            {
                return data.chosenIndex;
            }

            int textIndex = Array.IndexOf(data.responses, data.chosenResponse);
            if (textIndex >= 0)
            {
                return textIndex;
            }

            return inRange ? data.chosenIndex : -1;
        }

        private static Action<QueryEventData> ConvertCallback(Action<string> callback) => callback == null ? null : eventData => callback(eventData.chosenResponse);

        /// <summary>
        /// Initiate a query. QueryUI sets up the query window using the parameters and relies on the Animator to open the window.
        /// </summary>
        /// <param name="id">A unique identifier for this query instance.</param>
        /// <param name="text">The query message.</param>
        /// <param name="responses">The possible responses.</param>
        /// <param name="initialSelection">The index of the initially selected response.</param>
        /// <param name="callback">The function to call when a response is chosen.</param>
        /// <param name="selectCallback">The function to call when a response is selected but not yet chosen.</param>
        public static void Initiate(string id, string text, string[] responses, int initialSelection, Action<QueryEventData> callback, Action<QueryEventData> selectCallback = null)
        {
            Initiate(id, text, string.Empty, responses, initialSelection, callback, selectCallback);
        }

        /// <summary>
        /// Initiate a query. QueryUI sets up the query window using the parameters and relies on the Animator to open the window.
        /// </summary>
        /// <param name="id">A unique identifier for this query instance.</param>
        /// <param name="text">The query message.</param>
        /// <param name="description">The query description text.</param>
        /// <param name="responses">The possible responses.</param>
        /// <param name="initialSelection">The index of the initially selected response.</param>
        /// <param name="callback">The function to call when a response is chosen.</param>
        /// <param name="selectCallback">The function to call when a response is selected but not yet chosen.</param>
        public static void Initiate(string id, string text, string description, string[] responses, int initialSelection, Action<QueryEventData> callback, Action<QueryEventData> selectCallback = null)
        {
            // Get the singleton instance of QueryUI.
            QueryProcessor processor = Instance;
            IQueryUI ui = null;
            if (processor != null)
            {
                ui = processor.m_queryUI != null && processor.m_queryUI.TryGetComponent(out IQueryUI queryUI) ? queryUI : processor.TryGetComponent(out IQueryUI attachedUI) ? attachedUI : null;
            }

            // If the QueryUI instance is not found, log an error and exit.
            if (ui == null)
            {
                Debug.LogError($"{nameof(QueryProcessor)} not properly set up.");
                return;
            }

            // Only one query can be open at a time.
            if (processor.m_isOpen)
            {
                Debug.LogWarning($"{nameof(QueryProcessor)}: query \"{text}\" refused because query \"{processor.m_openQuery.prompt}\" is still open. Wait for its answer, or call {nameof(QueryProcessor)}.{nameof(Cancel)} first.");
                return;
            }

            // Set the query ID and assign the provided callbacks and main text.
            processor.Id = id;
            processor.m_callback = callback;
            processor.m_selectCallback = selectCallback;
            processor.m_openQuery = new()
            {
                queryId = id,
                prompt = text,
                description = description,
                responses = responses,
                chosenResponse = string.Empty,
                chosenIndex = -1,
            };
            processor.m_isOpen = true;
            ui.Initialize(text, description, responses, initialSelection, processor.Callback, processor.SelectCallback);

            processor.m_onQueryStart?.Invoke(processor.m_openQuery);
        }

        /// <summary>
        /// Initiate a query. QueryUI sets up the query window using the parameters and relies on the Animator to open the window.
        /// </summary>
        /// <param name="id">A unique identifier for this query instance.</param>
        /// <param name="text">The query message.</param>
        /// <param name="responses">The possible responses.</param>
        /// <param name="callback">The function to call when a response is chosen.</param>
        /// <param name="selectCallback">The function to call when a response is selected but not yet chosen.</param>
        public static void Initiate(string id, string text, string[] responses, Action<QueryEventData> callback, Action<QueryEventData> selectCallback = null) => Initiate(id, text, responses, 0, callback, selectCallback);

        /// <summary>
        /// Initiate a query. QueryUI sets up the query window using the parameters and relies on the Animator to open the window.
        /// </summary>
        /// <param name="id">A unique identifier for this query instance.</param>
        /// <param name="text">The query message.</param>
        /// <param name="description">The query description text.</param>
        /// <param name="responses">The possible responses.</param>
        /// <param name="initialSelection">The initially selected response.</param>
        /// <param name="callback">The function to call when a response is chosen.</param>
        /// <param name="selectCallback">The function to call when a response is selected but not yet chosen.</param>
        public static void InitiateWithDescription(string id, string text, string description, string[] responses, int initialSelection, Action<QueryEventData> callback, Action<QueryEventData> selectCallback = null) => Initiate(id, text, description, responses, initialSelection, callback, selectCallback);

        /// <summary>
        /// Initiate a query. QueryUI sets up the query window using the parameters and relies on the Animator to open the window.
        /// </summary>
        /// <param name="id">A unique identifier for this query instance.</param>
        /// <param name="text">The query message.</param>
        /// <param name="description">The query description text.</param>
        /// <param name="responses">The possible responses.</param>
        /// <param name="callback">The function to call when a response is chosen.</param>
        /// <param name="selectCallback">The function to call when a response is selected but not yet chosen.</param>
        public static void InitiateWithDescription(string id, string text, string description, string[] responses, Action<QueryEventData> callback, Action<QueryEventData> selectCallback = null) => Initiate(id, text, description, responses, 0, callback, selectCallback);

        /// <summary>
        /// Initiate a query. QueryUI sets up the query window using the parameters and relies on the Animator to open the window.
        /// </summary>
        /// <param name="text">The query message.</param>
        /// <param name="responses">The possible responses.</param>
        /// <param name="initialSelection">The index of the initially selected response.</param>
        /// <param name="callback">The function to call when a response is chosen.</param>
        /// <param name="selectCallback">The function to call when a response is selected but not yet chosen.</param>
        public static void Initiate(string text, string[] responses, int initialSelection, Action<QueryEventData> callback, Action<QueryEventData> selectCallback = null) => Initiate(string.Empty, text, responses, initialSelection, callback, selectCallback);

        /// <summary>
        /// Initiate a query. QueryUI sets up the query window using the parameters and relies on the Animator to open the window.
        /// </summary>
        /// <param name="text">The query message.</param>
        /// <param name="responses">The possible responses.</param>
        /// <param name="callback">The function to call when a response is chosen.</param>
        /// <param name="selectCallback">The function to call when a response is selected but not yet chosen.</param>
        public static void Initiate(string text, string[] responses, Action<QueryEventData> callback, Action<QueryEventData> selectCallback = null) => Initiate(string.Empty, text, responses, callback, selectCallback);

        /// <summary>
        /// Initiate a query. QueryUI sets up the query window using the parameters and relies on the Animator to open the window.
        /// </summary>
        /// <param name="id">A unique identifier for this query instance.</param>
        /// <param name="text">The query message.</param>
        /// <param name="responses">The possible responses.</param>
        /// <param name="callback">The function to call when a response is chosen.</param>
        /// <param name="selectCallback">The function to call when a response is selected but not yet chosen.</param>
        public static void Initiate(string id, string text, string[] responses, Action<string> callback, Action<QueryEventData> selectCallback = null)
            => Initiate(id, text, responses, ConvertCallback(callback), selectCallback);

        /// <summary>
        /// Initiate a query. QueryUI sets up the query window using the parameters and relies on the Animator to open the window.
        /// </summary>
        /// <param name="id">A unique identifier for this query instance.</param>
        /// <param name="text">The query message.</param>
        /// <param name="description">The query description text.</param>
        /// <param name="responses">The possible responses.</param>
        /// <param name="callback">The function to call when a response is chosen.</param>
        /// <param name="selectCallback">The function to call when a response is selected but not yet chosen.</param>
        public static void InitiateWithDescription(string id, string text, string description, string[] responses, Action<string> callback, Action<QueryEventData> selectCallback = null)
            => InitiateWithDescription(id, text, description, responses, ConvertCallback(callback), selectCallback);

        /// <summary>
        /// Initiate a query. QueryUI sets up the query window using the parameters and relies on the Animator to open the window.
        /// </summary>
        /// <param name="text">The query message.</param>
        /// <param name="responses">The possible responses.</param>
        /// <param name="callback">The function to call when a response is chosen.</param>
        /// <param name="selectCallback">The function to call when a response is selected but not yet chosen.</param>
        public static void Initiate(string text, string[] responses, Action<string> callback, Action<QueryEventData> selectCallback = null) => Initiate(string.Empty, text, responses, callback, selectCallback);

        /// <summary>
        /// Initiate a query. QueryUI sets up the query window using the parameters and relies on the Animator to open the window.
        /// </summary>
        /// <param name="text">The query message.</param>
        /// <param name="description">The query description text.</param>
        /// <param name="responses">The possible responses.</param>
        /// <param name="initialSelection">The initially selected response.</param>
        /// <param name="callback">The function to call when a response is chosen.</param>
        /// <param name="selectCallback">The function to call when a response is selected but not yet chosen.</param>
        public static void InitiateWithDescription(string text, string description, string[] responses, int initialSelection, Action<string> callback, Action<QueryEventData> selectCallback = null)
            => InitiateWithDescription(string.Empty, text, description, responses, initialSelection, ConvertCallback(callback), selectCallback);

        /// <summary>
        /// Initiate a query. QueryUI sets up the query window using the parameters and relies on the Animator to open the window.
        /// </summary>
        /// <param name="text">The query message.</param>
        /// <param name="description">The query description text.</param>
        /// <param name="responses">The possible responses.</param>
        /// <param name="callback">The function to call when a response is chosen.</param>
        /// <param name="selectCallback">The function to call when a response is selected but not yet chosen.</param>
        public static void InitiateWithDescription(string text, string description, string[] responses, Action<string> callback, Action<QueryEventData> selectCallback = null)
            => InitiateWithDescription(string.Empty, text, description, responses, 0, ConvertCallback(callback), selectCallback);

        /// <summary>
        /// Display an alert with a confirm and cancel button.
        /// </summary>
        /// <param name="id">A unique identifier for this query instance.</param>
        /// <param name="text">The alert text.</param>
        /// <param name="confirmText">The confirm button label.</param>
        /// <param name="cancelText">The cancel button label.</param>
        /// <param name="callback">The function to call when the alert is closed.</param>
        public static void Alert(string id, string text, string confirmText, string cancelText, Action<string> callback)
        {
            if (!string.IsNullOrEmpty(cancelText))
            {
                Initiate(id, text, new string[] { confirmText, cancelText }, callback);
            }
            else
            {
                Initiate(id, text, new string[] { confirmText }, callback);
            }
        }

        /// <summary>
        /// Display an alert with a confirm and cancel button.
        /// </summary>
        /// <param name="text">The alert text.</param>
        /// <param name="confirmText">The confirm button label.</param>
        /// <param name="cancelText">The cancel button label.</param>
        /// <param name="callback">The function to call when the alert is closed.</param>
        public static void Alert(string text, string confirmText, string cancelText, Action<string> callback) => Alert(string.Empty, text, confirmText, cancelText, callback);

        /// <summary>
        /// Display an alert with a confirm and cancel button.
        /// </summary>
        /// <param name="text">The alert text.</param>
        /// <param name="confirmText">The confirm button label.</param>
        /// <param name="cancelText">The cancel button label.</param>
        public static void Alert(string text, string confirmText, string cancelText) => Alert(text, confirmText, cancelText, null);

        /// <summary>
        /// Display an alert.
        /// </summary>
        /// <param name="text">The alert text.</param>
        /// <param name="callback">The function to call when the alert is closed.</param>
        /// <param name="confirmText">The confirm button label.</param>
        public static void Alert(string text, Action<string> callback, string confirmText = "OK") => Alert(text, confirmText, string.Empty, callback);

        /// <summary>
        /// Display an alert.
        /// </summary>
        /// <param name="text">The alert text.</param>
        /// <param name="confirmText">The confirm button label.</param>
        public static void Alert(string text, string confirmText = "OK") => Alert(text, confirmText, string.Empty);
    }
}
