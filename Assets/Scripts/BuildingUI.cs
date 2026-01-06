using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;

/// <summary>
/// Manages the UI for selecting which object to place.
/// Creates buttons for each placeable object prefab.
/// </summary>
public class BuildingUI : MonoBehaviour
{
    [Header("References")]
    public BuildingController buildingController;
    public Transform buttonContainer; // Parent transform for object buttons
    public GameObject buttonPrefab;
    public Button selectModeButton;
    
    [Header("Available Objects")]
    public List<PlaceableObject> availableObjects = new List<PlaceableObject>();
    
    [Header("UI Settings")]
    public Color selectedButtonColor = new Color(0.8f, 1f, 0.8f);
    public Color normalButtonColor = Color.white;
    
    private List<Button> objectButtons = new List<Button>();
    private Button currentlySelectedButton;
    
    private void Start()
    {
        CreateObjectButtons();
        selectModeButton.onClick.AddListener(DeselectCurrentButton);
        
        // Don't auto-select any object - start in selection mode
        // Players can click a button to enter placement mode
    }

    private void Update() {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            DeselectCurrentButton();
        }
    }
    
    private void CreateObjectButtons()
    {
        objectButtons.Clear();
        
        // Create a button for each available object
        for (int i = 0; i < availableObjects.Count; i++)
        {
            var objPrefab = availableObjects[i];
            GameObject buttonObj;
            
            if (buttonPrefab != null)
            {
                buttonObj = Instantiate(buttonPrefab, buttonContainer);
            }
            else
            {
                // Create a simple button if no prefab is provided
                buttonObj = CreateDefaultButton();
                buttonObj.transform.SetParent(buttonContainer, false);
            }
            
            Button button = buttonObj.GetComponent<Button>();
            if (button == null)
            {
                button = buttonObj.AddComponent<Button>();
            }
            
            // Setup button visual
            Image buttonImage = buttonObj.GetComponent<Image>();
            if (buttonImage == null)
            {
                buttonImage = buttonObj.AddComponent<Image>();
                buttonImage.color = normalButtonColor;
            }
            
            // Setup button text
            TextMeshProUGUI buttonText = buttonObj.GetComponentInChildren<TextMeshProUGUI>();
            string sizeText = $"{objPrefab.gameObject.name}\n";
            
            if (buttonText == null)
            {
                // Try regular Text component
                Text regularText = buttonObj.GetComponentInChildren<Text>();
                if (regularText != null)
                {
                    regularText.text = sizeText;
                }
            }
            else
            {
                buttonText.text = sizeText;
            }
            
            // Add click listener
            int index = i; // Capture for lambda
            Button capturedButton = button; // Capture for lambda
            button.onClick.AddListener(() => {
                // Toggle behavior: if clicking the already-selected button, deselect it
                if (currentlySelectedButton == capturedButton)
                {
                    DeselectCurrentButton();
                }
                else
                {
                    SelectObject(index);
                }
            });
            
            objectButtons.Add(button);
        }
    }
    
    private GameObject CreateDefaultButton()
    {
        GameObject buttonObj = new GameObject("ObjectButton");
        RectTransform rectTransform = buttonObj.AddComponent<RectTransform>();
        rectTransform.sizeDelta = new Vector2(100, 80);
        
        Image image = buttonObj.AddComponent<Image>();
        image.color = normalButtonColor;
        
        GameObject textObj = new GameObject("Text");
        textObj.transform.SetParent(buttonObj.transform, false);
        
        RectTransform textRect = textObj.AddComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.sizeDelta = Vector2.zero;
        textRect.anchoredPosition = Vector2.zero;
        
        // Try to add TextMeshProUGUI, fall back to regular Text if not available
        TextMeshProUGUI tmpText = textObj.AddComponent<TextMeshProUGUI>();
        if (tmpText == null)
        {
            Text regularText = textObj.AddComponent<Text>();
            regularText.alignment = TextAnchor.MiddleCenter;
            regularText.color = Color.black;
        }
        else
        {
            tmpText.alignment = TextAlignmentOptions.Center;
            tmpText.color = Color.black;
        }
        
        return buttonObj;
    }
    
    private void SelectObject(int index)
    {
        if (index < 0 || index >= availableObjects.Count)
            return;
        
        // Update button colors
        if (currentlySelectedButton != null)
        {
            Image prevImage = currentlySelectedButton.GetComponent<Image>();
            if (prevImage != null)
            {
                prevImage.color = normalButtonColor;
            }
        }
        
        Button selectedButton = objectButtons[index];
        currentlySelectedButton = selectedButton;
        
        Image selectedImage = selectedButton.GetComponent<Image>();
        if (selectedImage != null)
        {
            selectedImage.color = selectedButtonColor;
        }

        // Tell building controller to start placement mode
        if (buildingController != null)
        {
            buildingController.StartPlacementMode(availableObjects[index]);
        }
        else
        {
            Debug.LogError("BuildingUI: BuildingController reference is null!");
        }
    }
    
    /// <summary>
    /// Deselects the currently selected object type button
    /// Can be called by clicking the same button again or via other UI
    /// </summary>
    private void DeselectCurrentButton()
    {
        if (currentlySelectedButton != null)
        {
            Image prevImage = currentlySelectedButton.GetComponent<Image>();
            if (prevImage != null)
            {
                prevImage.color = normalButtonColor;
            }
            currentlySelectedButton = null;
        }

        // Tell building controller to cancel placement mode
        if (buildingController != null)
        {
            buildingController.CancelPlacementMode();
        }
    }
}

