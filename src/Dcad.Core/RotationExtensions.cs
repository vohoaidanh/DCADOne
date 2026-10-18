// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core;

public static class RotationExtensions
{
    public static Rotation Add(this Rotation rotation, Rotation by) => (Rotation)(((int)rotation + (int)by) % 4);

    public static int ToDegrees(this Rotation rotation) => (int)rotation * 90;
}
