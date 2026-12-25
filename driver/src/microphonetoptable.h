/*++

Copyright (c) Microsoft Corporation All Rights Reserved
Modified by CroketWorld in 2026 for CrkwVirtualAudio. Licensed under the MS-PL.

Module Name:

    microphonetoptable.h

Abstract:

    Declaration of topology tables.
--*/

#ifndef _CRKWVIRTUALAUDIO_MICROPHONETOPTABLE_H_
#define _CRKWVIRTUALAUDIO_MICROPHONETOPTABLE_H_

// {2C91F4E8-B06D-4A57-8F13-D4E9067B5A2C}
static const GUID CRKW_MICROPHONE_NAME =
{ 0x2c91f4e8, 0xb06d, 0x4a57, { 0x8f, 0x13, 0xd4, 0xe9, 0x06, 0x7b, 0x5a, 0x2c } };

//=============================================================================
static
KSDATARANGE MicrophoneTopoPinDataRangesBridge[] =
{
 {
   sizeof(KSDATARANGE),
   0,
   0,
   0,
   STATICGUIDOF(KSDATAFORMAT_TYPE_AUDIO),
   STATICGUIDOF(KSDATAFORMAT_SUBTYPE_ANALOG),
   STATICGUIDOF(KSDATAFORMAT_SPECIFIER_NONE)
 }
};

//=============================================================================
static
PKSDATARANGE MicrophoneTopoPinDataRangePointersBridge[] =
{
  &MicrophoneTopoPinDataRangesBridge[0]
};

//=============================================================================
static
PCPIN_DESCRIPTOR MicrophoneTopoMiniportPins[] =
{
  // KSPIN_TOPO_MIC_ELEMENTS
  {
    0,
    0,
    0,                                                  // InstanceCount
    NULL,                                               // AutomationTable
    {                                                   // KsPinDescriptor
      0,                                                // InterfacesCount
      NULL,                                             // Interfaces
      0,                                                // MediumsCount
      NULL,                                             // Mediums
      SIZEOF_ARRAY(MicrophoneTopoPinDataRangePointersBridge),// DataRangesCount
      MicrophoneTopoPinDataRangePointersBridge,            // DataRanges
      KSPIN_DATAFLOW_IN,                                // DataFlow
      KSPIN_COMMUNICATION_NONE,                         // Communication
      &KSNODETYPE_MICROPHONE,                           // Category
      &CRKW_MICROPHONE_NAME,                            // Name: MediaCategories in the INF
      0                                                 // Reserved
    }
  },
  // KSPIN_TOPO_BRIDGE
  {
    0,
    0,
    0,                                                  // InstanceCount
    NULL,                                               // AutomationTable
    {                                                   // KsPinDescriptor
      0,                                                // InterfacesCount
      NULL,                                             // Interfaces
      0,                                                // MediumsCount
      NULL,                                             // Mediums
      SIZEOF_ARRAY(MicrophoneTopoPinDataRangePointersBridge),// DataRangesCount
      MicrophoneTopoPinDataRangePointersBridge,            // DataRanges
      KSPIN_DATAFLOW_OUT,                               // DataFlow
      KSPIN_COMMUNICATION_NONE,                         // Communication
      &KSCATEGORY_AUDIO,                                // Category
      NULL,                                             // Name
      0                                                 // Reserved
    }
  }
};

//=============================================================================
static
KSJACK_DESCRIPTION MicrophoneJackDescBridge =
{
    KSAUDIO_SPEAKER_STEREO,
    JACKDESC_RGB(0xB3,0xC9,0x8C),              // Color spec for green
    eConnTypeUnknown,
    eGeoLocFront,
    eGenLocPrimaryBox,
    ePortConnIntegratedDevice,
    TRUE
};

// Only return a KSJACK_DESCRIPTION for the physical bridge pin.
static
PKSJACK_DESCRIPTION MicrophoneJackDescriptions[] =
{
    &MicrophoneJackDescBridge,
    NULL
};

//=============================================================================
// No volume or mute nodes: Windows applies the volume in software.

static
PCCONNECTION_DESCRIPTOR MicrophoneTopoMiniportConnections[] =
{
    //  FromNode,                 FromPin,                    ToNode,                 ToPin
    {   PCFILTER_NODE,            KSPIN_TOPO_MIC_ELEMENTS,  PCFILTER_NODE,          KSPIN_TOPO_BRIDGE }
};

//=============================================================================
static
PCPROPERTY_ITEM PropertiesMicrophoneTopoFilter[] =
{
    {
        &KSPROPSETID_Jack,
        KSPROPERTY_JACK_DESCRIPTION,
        KSPROPERTY_TYPE_GET |
        KSPROPERTY_TYPE_BASICSUPPORT,
        PropertyHandler_MicrophoneTopoFilter
    },
    {
        &KSPROPSETID_Jack,
        KSPROPERTY_JACK_DESCRIPTION2,
        KSPROPERTY_TYPE_GET |
        KSPROPERTY_TYPE_BASICSUPPORT,
        PropertyHandler_MicrophoneTopoFilter
    }
};

DEFINE_PCAUTOMATION_TABLE_PROP(AutomationMicrophoneTopoFilter, PropertiesMicrophoneTopoFilter);

//=============================================================================
static
PCFILTER_DESCRIPTOR MicrophoneTopoMiniportFilterDescriptor =
{
  0,                                            // Version
  &AutomationMicrophoneTopoFilter,                 // AutomationTable
  sizeof(PCPIN_DESCRIPTOR),                     // PinSize
  SIZEOF_ARRAY(MicrophoneTopoMiniportPins),        // PinCount
  MicrophoneTopoMiniportPins,                      // Pins
  sizeof(PCNODE_DESCRIPTOR),                    // NodeSize
  0,                                              // NodeCount
  NULL,                                         // Nodes
  SIZEOF_ARRAY(MicrophoneTopoMiniportConnections), // ConnectionCount
  MicrophoneTopoMiniportConnections,               // Connections
  0,                                            // CategoryCount
  NULL                                          // Categories
};

#endif // _CRKWVIRTUALAUDIO_MICROPHONETOPTABLE_H_
