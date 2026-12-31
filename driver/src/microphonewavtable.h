/*++

Copyright (c) Microsoft Corporation All Rights Reserved
Modified by CroketWorld in 2026 for CrkwVirtualAudio. Licensed under the MS-PL.

Module Name:

    microphonewavtable.h

Abstract:-

    Declaration of wave miniport tables for the mic array.

--*/

#ifndef _CRKWVIRTUALAUDIO_MICROPHONEWAVTABLE_H_
#define _CRKWVIRTUALAUDIO_MICROPHONEWAVTABLE_H_

//
// Mic array range.
//
#define MICROPHONE_RAW_CHANNELS                   2       // Channels for raw mode
#define MICROPHONE_DEVICE_MAX_CHANNELS            2       // Max channels overall
#define MICROPHONE_BITS_PER_SAMPLE_PCM            16      // Same format as the render endpoint
#define MICROPHONE_RAW_SAMPLE_RATE                48000   // Raw sample rate

//
// Max # of pin instances.
//
#define MICROPHONE_MAX_INPUT_STREAMS              1

//=============================================================================
static
KSDATAFORMAT_WAVEFORMATEXTENSIBLE MicrophonePinSupportedDeviceFormats[] =
{
    // 48 KHz 16-bit 2 channels
    {
        {
            sizeof(KSDATAFORMAT_WAVEFORMATEXTENSIBLE),
            0,
            0,
            0,
            STATICGUIDOF(KSDATAFORMAT_TYPE_AUDIO),
            STATICGUIDOF(KSDATAFORMAT_SUBTYPE_PCM),
            STATICGUIDOF(KSDATAFORMAT_SPECIFIER_WAVEFORMATEX)
        },
        {
            {
                WAVE_FORMAT_EXTENSIBLE,
                2,
                48000,
                192000,
                4,
                16,
                sizeof(WAVEFORMATEXTENSIBLE) - sizeof(WAVEFORMATEX)
            },
            16,
            KSAUDIO_SPEAKER_STEREO,
            STATICGUIDOF(KSDATAFORMAT_SUBTYPE_PCM)
        }
    }
};

//
// Supported modes (only on streaming pins).
//
static
MODE_AND_DEFAULT_FORMAT MicrophonePinSupportedDeviceModes[] =
{
    {
        STATIC_AUDIO_SIGNALPROCESSINGMODE_DEFAULT,
        &MicrophonePinSupportedDeviceFormats[0].DataFormat
    }
};

//
// The entries here must follow the same order as the filter's pin
// descriptor array.
//
static
PIN_DEVICE_FORMATS_AND_MODES MicrophonePinDeviceFormatsAndModes[] =
{
    {
        BridgePin,
        NULL,
        0,
        NULL,
        0
    },
    {
        SystemCapturePin,
        MicrophonePinSupportedDeviceFormats,
        SIZEOF_ARRAY(MicrophonePinSupportedDeviceFormats),
        MicrophonePinSupportedDeviceModes,
        SIZEOF_ARRAY(MicrophonePinSupportedDeviceModes)
    }
};

//=============================================================================
// Data ranges
//
// See CMiniportWaveRT::DataRangeIntersection.
//
static
KSDATARANGE_AUDIO MicrophonePinDataRangesRawStream[] =
{
    {
        {
            sizeof(KSDATARANGE_AUDIO),
            KSDATARANGE_ATTRIBUTES,         // An attributes list follows this data range
            0,
            0,
            STATICGUIDOF(KSDATAFORMAT_TYPE_AUDIO),
            STATICGUIDOF(KSDATAFORMAT_SUBTYPE_PCM),
            STATICGUIDOF(KSDATAFORMAT_SPECIFIER_WAVEFORMATEX)
        },
        MICROPHONE_RAW_CHANNELS,
        MICROPHONE_BITS_PER_SAMPLE_PCM,
        MICROPHONE_BITS_PER_SAMPLE_PCM,
        MICROPHONE_RAW_SAMPLE_RATE,
        MICROPHONE_RAW_SAMPLE_RATE
    },
};

static
PKSDATARANGE MicrophonePinDataRangePointersStream[] =
{
    // All supported device formats should be listed in the DataRange.
    PKSDATARANGE(&MicrophonePinDataRangesRawStream[0]),
    PKSDATARANGE(&PinDataRangeAttributeList),
};

//=============================================================================
static
KSDATARANGE MicrophonePinDataRangesBridge[] =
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

static
PKSDATARANGE MicrophonePinDataRangePointersBridge[] =
{
    &MicrophonePinDataRangesBridge[0]
};

//=============================================================================
static
PCPIN_DESCRIPTOR MicrophoneWaveMiniportPins[] =
{
    // Wave In Bridge Pin (Capture - From Topology) KSPIN_WAVE_BRIDGE
    {
        0,
        0,
        0,
        NULL,
        {
            0,
            NULL,
            0,
            NULL,
            SIZEOF_ARRAY(MicrophonePinDataRangePointersBridge),
            MicrophonePinDataRangePointersBridge,
            KSPIN_DATAFLOW_IN,
            KSPIN_COMMUNICATION_NONE,
            &KSCATEGORY_AUDIO,
            NULL,
            0
        }
    },
    // Wave In Streaming Pin (Capture) KSPIN_WAVE_HOST
    {
        MICROPHONE_MAX_INPUT_STREAMS,
        MICROPHONE_MAX_INPUT_STREAMS,
        0,
        NULL,
        {
            0,
            NULL,
            0,
            NULL,
            SIZEOF_ARRAY(MicrophonePinDataRangePointersStream),
            MicrophonePinDataRangePointersStream,
            KSPIN_DATAFLOW_OUT,
            KSPIN_COMMUNICATION_SINK,
            &KSCATEGORY_AUDIO,
            &KSAUDFNAME_RECORDING_CONTROL,
            0
        }
    }
};

//=============================================================================
static
PCNODE_DESCRIPTOR MicrophoneWaveMiniportNodes[] =
{
    // KSNODE_WAVE_ADC
    {
        0,                      // Flags
        NULL,                   // AutomationTable
        &KSNODETYPE_ADC,        // Type
        NULL                    // Name
    }
};

//=============================================================================
static
PCCONNECTION_DESCRIPTOR MicrophoneWaveMiniportConnections[] =
{
    { PCFILTER_NODE,        KSPIN_WAVE_BRIDGE,      KSNODE_WAVE_ADC,     1 },
    { KSNODE_WAVE_ADC,      0,                      PCFILTER_NODE,       KSPIN_WAVEIN_HOST },
};

//=============================================================================

static
PCPROPERTY_ITEM PropertiesMicrophoneWaveFilter[] =
{
    {
        &KSPROPSETID_Pin,
        KSPROPERTY_PIN_PROPOSEDATAFORMAT,
        KSPROPERTY_TYPE_SET | KSPROPERTY_TYPE_BASICSUPPORT,
        PropertyHandler_WaveFilter
    },
    {
        &KSPROPSETID_Pin,
        KSPROPERTY_PIN_PROPOSEDATAFORMAT2,
        KSPROPERTY_TYPE_GET | KSPROPERTY_TYPE_BASICSUPPORT,
        PropertyHandler_WaveFilter
    }
};

DEFINE_PCAUTOMATION_TABLE_PROP(AutomationMicrophoneWaveFilter, PropertiesMicrophoneWaveFilter);

//=============================================================================
static
PCFILTER_DESCRIPTOR MicrophoneWaveMiniportFilterDescriptor =
{
    0,                                              // Version
    &AutomationMicrophoneWaveFilter,                  // AutomationTable
    sizeof(PCPIN_DESCRIPTOR),                       // PinSize
    SIZEOF_ARRAY(MicrophoneWaveMiniportPins),         // PinCount
    MicrophoneWaveMiniportPins,                       // Pins
    sizeof(PCNODE_DESCRIPTOR),                      // NodeSize
    SIZEOF_ARRAY(MicrophoneWaveMiniportNodes),        // NodeCount
    MicrophoneWaveMiniportNodes,                      // Nodes
    SIZEOF_ARRAY(MicrophoneWaveMiniportConnections),  // ConnectionCount
    MicrophoneWaveMiniportConnections,                // Connections
    0,                                              // CategoryCount
    NULL                                            // Categories  - use defaults (audio, render, capture)
};

#endif // _CRKWVIRTUALAUDIO_MICROPHONEWAVTABLE_H_
