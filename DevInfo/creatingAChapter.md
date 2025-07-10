# Creating a Chapter

Welcome to GPhys and the world of custom campaign development for Gorilla Tag! This guide walks you through the basics of creating your own campaign chapters within the GPhys mod.

## Overview

A campaign in GPhys is composed of multiple chapters. Each chapter contains one or more maps, and each map is made up of individual rooms. The core abstract types you will be working with in C# are:
- **CampaignChapter**: The container for your maps and chapter-level settings.
- **CampaignMap**: Represents a map or scene within a chapter.
- **CampaignMapRoom**: Represents a specific room or section within a map.
- **CampaignManager**: Handles the initialization and management of campaign-related activities.

## Step-by-Step Guide

### 1. Create Your Campaign Chapter

- **Subclass CampaignChapter**: Create a new class that inherits from `CampaignChapter`.
- **Initialize Chapter Properties**: In your constructor, provide a unique identifier (`Id`), display name (`Title`), order, and the list of maps (`Maps`) that belong to this chapter.

### 2. Define Your Campaign Maps

- **Subclass CampaignMap**: Define each map by inheriting from `CampaignMap`.
- **Assign Map Details**: In your map subclass, set up properties including a unique `Id`, display `Title`, order, the parent chapter's `ChapterId`, and a list of rooms (`Rooms`).

### 3. Define the Rooms on Your Map

- **Subclass CampaignMapRoom**: For each room or area, create a class that inherits from `CampaignMapRoom`.
- **Configure the Room**: In your room subclass constructor, pass in a unique `Id`, `Title`, order, and the associated map’s `MapId`.

### 4. Integrate with CampaignManager

- **Initialization**: Ensure the `CampaignManager` is properly initialized by calling its `Init()` method from your game’s startup.
- **Entering Campaign Mode**: Call the `EnterCampaignMode()` method when you need to switch to campaign mode. This method sets up your maps and loads the first map as needed.


## Tips for New Developers

- **Unique IDs are essential**: Ensure every chapter, map, and room has a unique identifier.
- **Ordering Matters**: The `Order` property determines how chapters, maps, and rooms are displayed in sequence.
- **Immutable Configuration**: The provided properties are read-only. Assign their values only during object initialization.
- **Debugging**: Utilize Unity's `Debug.Log` for logging and troubleshooting during campaign mode initialization and transitions.
- **Integration**: Make sure to integrate your chapter definitions with the `CampaignManager` so that they load correctly when entering campaign mode.

## Example: Implementing a Simple Chapter, Map, and Rooms

Below is a minimal example showing how to define a chapter with a map and two rooms.

### 1. Define Your Rooms

```cs
using GPhys.Types.Abstracts;
using System;
using System.Collections.Generic;
using System.Text;

namespace GPhys.Types.Campaign.Test.Maps.Rooms
{
    public class TestRoom1 : CampaignMapRoom
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="TestRoom1"/> class.
        /// </summary>
        public TestRoom1() : base("test_room_1", "Test Room 1", 0, "test_map")
        {
        }
    }
}

using GPhys.Types.Abstracts;
using System;
using System.Collections.Generic;
using System.Text;

namespace GPhys.Types.Campaign.Test.Maps.Rooms
{
    public class TestRoom2 : CampaignMapRoom
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="TestRoom2"/> class.
        /// </summary>
        public TestRoom2() : base("test_room_2", "Test Room 2", 1, "test_map")
        {
        }
    }
}
```

### 2. Define Your Map


```cs
using GPhys.Types.Abstracts;
using System;
using System.Collections.Generic;
using System.Text;

namespace GPhys.Types.Campaign.Test.Maps
{
    public class TestMap : CampaignMap
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="TestMap"/> class.
        /// </summary>
        public TestMap() : base("test_map", "Test Map", 0, "test_chapter", new List<CampaignMapRoom>())
        { }
    }
}
```

### 3. Define Your Chapter


```cs
using GPhys.Types.Abstracts;
using System;
using System.Collections.Generic;
using System.Text;

namespace GPhys.Types.Campaign.Test.Chapters
{
    public class TestChapter : CampaignChapter
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="TestChapter"/> class.
        /// </summary>
        public TestChapter() : base("test_chapter", "Test Chapter", 0, new List<CampaignMap>())
        { }
    }
}
```