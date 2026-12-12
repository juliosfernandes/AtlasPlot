// Adapted from https://gist.github.com/mikhailov-work/6a308c20e494d9e0ccc29036b28faa7a
/*
--- NOTICE BEGIN ---
   Copyright 2019 Google LLC

   Licensed under the Apache License, Version 2.0 (the "License");
   you may not use this file except in compliance with the License.
   You may obtain a copy of the License at

       http://www.apache.org/licenses/LICENSE-2.0

   Unless required by applicable law or agreed to in writing, software
   distributed under the License is distributed on an "AS IS" BASIS,
   WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
   See the License for the specific language governing permissions and
   limitations under the License.

                                 Apache License
                           Version 2.0, January 2004
                        http://www.apache.org/licenses/

   TERMS AND CONDITIONS FOR USE, REPRODUCTION, AND DISTRIBUTION

   1. Definitions.

      "License" shall mean the terms and conditions for use, reproduction,
      and distribution as defined by Sections 1 through 9 of this document.

      "Licensor" shall mean the copyright owner or entity authorized by
      the copyright owner that is granting the License.

      "Legal Entity" shall mean the union of the acting entity and all
      other entities that control, are controlled by, or are under common
      control with that entity. For the purposes of this definition,
      "control" means (i) the power, direct or indirect, to cause the
      direction or management of such entity, whether by contract or
      otherwise, or (ii) ownership of fifty percent (50%) or more of the
      outstanding shares, or (iii) beneficial ownership of such entity.

      "You" (or "Your") shall mean an individual or Legal Entity
      exercising permissions granted by this License.

      "Source" form shall mean the preferred form for making modifications,
      including but not limited to software source code, documentation
      source, and configuration files.

      "Object" form shall mean any form resulting from mechanical
      transformation or translation of a Source form, including but
      not limited to compiled object code, generated documentation,
      and conversions to other media types.

      "Work" shall mean the work of authorship, whether in Source or
      Object form, made available under the License, as indicated by a
      copyright notice that is included in or attached to the work
      (an example is provided in the Appendix below).

      "Derivative Works" shall mean any work, whether in Source or Object
      form, that is based on (or derived from) the Work and for which the
      editorial revisions, annotations, elaborations, or other modifications
      represent, as a whole, an original work of authorship. For the purposes
      of this License, Derivative Works shall not include works that remain
      separable from, or merely link (or bind by name) to the interfaces of,
      the Work and Derivative Works thereof.

      "Contribution" shall mean any work of authorship, including
      the original version of the Work and any modifications or additions
      to that Work or Derivative Works thereof, that is intentionally
      submitted to Licensor for inclusion in the Work by the copyright owner
      or by an individual or Legal Entity authorized to submit on behalf of
      the copyright owner. For the purposes of this definition, "submitted"
      means any form of electronic, verbal, or written communication sent
      to the Licensor or its representatives, including but not limited to
      communication on electronic mailing lists, source code control systems,
      and issue tracking systems that are managed by, or on behalf of, the
      Licensor for the purpose of discussing and improving the Work, but
      excluding communication that is conspicuously marked or otherwise
      designated in writing by the copyright owner as "Not a Contribution."

      "Contributor" shall mean Licensor and any individual or Legal Entity
      on behalf of whom a Contribution has been received by Licensor and
      subsequently incorporated within the Work.

   2. Grant of Copyright License. Subject to the terms and conditions of
      this License, each Contributor hereby grants to You a perpetual,
      worldwide, non-exclusive, no-charge, royalty-free, irrevocable
      copyright license to reproduce, prepare Derivative Works of,
      publicly display, publicly perform, sublicense, and distribute the
      Work and such Derivative Works in Source or Object form.

   3. Grant of Patent License. Subject to the terms and conditions of
      this License, each Contributor hereby grants to You a perpetual,
      worldwide, non-exclusive, no-charge, royalty-free, irrevocable
      (except as stated in this section) patent license to make, have made,
      use, offer to sell, sell, import, and otherwise transfer the Work,
      where such license applies only to those patent claims licensable
      by such Contributor that are necessarily infringed by their
      Contribution(s) alone or by combination of their Contribution(s)
      with the Work to which such Contribution(s) was submitted. If You
      institute patent litigation against any entity (including a
      cross-claim or counterclaim in a lawsuit) alleging that the Work
      or a Contribution incorporated within the Work constitutes direct
      or contributory patent infringement, then any patent licenses
      granted to You under this License for that Work shall terminate
      as of the date such litigation is filed.

   4. Redistribution. You may reproduce and distribute copies of the
      Work or Derivative Works thereof in any medium, with or without
      modifications, and in Source or Object form, provided that You
      meet the following conditions:

      (a) You must give any other recipients of the Work or
          Derivative Works a copy of this License; and

      (b) You must cause any modified files to carry prominent notices
          stating that You changed the files; and

      (c) You must retain, in the Source form of any Derivative Works
          that You distribute, all copyright, patent, trademark, and
          attribution notices from the Source form of the Work,
          excluding those notices that do not pertain to any part of
          the Derivative Works; and

      (d) If the Work includes a "NOTICE" text file as part of its
          distribution, then any Derivative Works that You distribute must
          include a readable copy of the attribution notices contained
          within such NOTICE file, excluding those notices that do not
          pertain to any part of the Derivative Works, in at least one
          of the following places: within a NOTICE text file distributed
          as part of the Derivative Works; within the Source form or
          documentation, if provided along with the Derivative Works; or,
          within a display generated by the Derivative Works, if and
          wherever such third-party notices normally appear. The contents
          of the NOTICE file are for informational purposes only and
          do not modify the License. You may add Your own attribution
          notices within Derivative Works that You distribute, alongside
          or as an addendum to the NOTICE text from the Work, provided
          that such additional attribution notices cannot be construed
          as modifying the License.

      You may add Your own copyright statement to Your modifications and
      may provide additional or different license terms and conditions
      for use, reproduction, or distribution of Your modifications, or
      for any such Derivative Works as a whole, provided Your use,
      reproduction, and distribution of the Work otherwise complies with
      the conditions stated in this License.

   5. Submission of Contributions. Unless You explicitly state otherwise,
      any Contribution intentionally submitted for inclusion in the Work
      by You to the Licensor shall be under the terms and conditions of
      this License, without any additional terms or conditions.
      Notwithstanding the above, nothing herein shall supersede or modify
      the terms of any separate license agreement you may have executed
      with Licensor regarding such Contributions.

   6. Trademarks. This License does not grant permission to use the trade
      names, trademarks, service marks, or product names of the Licensor,
      except as required for reasonable and customary use in describing the
      origin of the Work and reproducing the content of the NOTICE file.

   7. Disclaimer of Warranty. Unless required by applicable law or
      agreed to in writing, Licensor provides the Work (and each
      Contributor provides its Contributions) on an "AS IS" BASIS,
      WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or
      implied, including, without limitation, any warranties or conditions
      of TITLE, NON-INFRINGEMENT, MERCHANTABILITY, or FITNESS FOR A
      PARTICULAR PURPOSE. You are solely responsible for determining the
      appropriateness of using or redistributing the Work and assume any
      risks associated with Your exercise of permissions under this License.

   8. Limitation of Liability. In no event and under no legal theory,
      whether in tort (including negligence), contract, or otherwise,
      unless required by applicable law (such as deliberate and grossly
      negligent acts) or agreed to in writing, shall any Contributor be
      liable to You for damages, including any direct, indirect, special,
      incidental, or consequential damages of any character arising as a
      result of this License or out of the use or inability to use the
      Work (including but not limited to damages for loss of goodwill,
      work stoppage, computer failure or malfunction, or any and all
      other commercial damages or losses), even if such Contributor
      has been advised of the possibility of such damages.

   9. Accepting Warranty or Additional Liability. While redistributing
      the Work or Derivative Works thereof, You may choose to offer,
      and charge a fee for, acceptance of support, warranty, indemnity,
      or other liability obligations and/or rights consistent with this
      License. However, in accepting such obligations, You may act only
      on Your own behalf and on Your sole responsibility, not on behalf
      of any other Contributor, and only if You agree to indemnify,
      defend, and hold each Contributor harmless for any liability
      incurred by, or claims asserted against, such Contributor by reason
      of your accepting any such warranty or additional liability.

   END OF TERMS AND CONDITIONS

   APPENDIX: How to apply the Apache License to your work.

      To apply the Apache License to your work, attach the following
      boilerplate notice, with the fields enclosed by brackets "[]"
      replaced with your own identifying information. (Don't include
      the brackets!)  The text should be enclosed in the appropriate
      comment syntax for the file format. We also recommend that a
      file or class name and description of purpose be included on the
      same "printed page" as the copyright notice for easier
      identification within third-party archives.

   Copyright [yyyy] [name of copyright owner]

   Licensed under the Apache License, Version 2.0 (the "License");
   you may not use this file except in compliance with the License.
   You may obtain a copy of the License at

       http://www.apache.org/licenses/LICENSE-2.0

   Unless required by applicable law or agreed to in writing, software
   distributed under the License is distributed on an "AS IS" BASIS,
   WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
   See the License for the specific language governing permissions and
   limitations under the License.
--- NOTICE END ---
*/

namespace AtlasPlot.Colormaps
{
    /// <summary>Turbo colormap (256 colors, the same as ScottPlot 5).</summary>
    public class Turbo : TableColormap
    {
        /// <summary>Creates the Turbo colormap.</summary>
        public Turbo() : base("Turbo", Table) { }

        private static readonly int[] Table =
        {
            0x30123B, 0x321543, 0x33184A, 0x341B51, 0x351E58, 0x36215F, 0x372466, 0x38276D,
            0x392A73, 0x3A2D79, 0x3B2F80, 0x3C3286, 0x3D358B, 0x3E3891, 0x3F3B97, 0x3F3E9C,
            0x4040A2, 0x4143A7, 0x4146AC, 0x4249B1, 0x424BB5, 0x434EBA, 0x4451BF, 0x4454C3,
            0x4456C7, 0x4559CB, 0x455CCF, 0x455ED3, 0x4661D6, 0x4664DA, 0x4666DD, 0x4669E0,
            0x466BE3, 0x476EE6, 0x4771E9, 0x4773EB, 0x4776EE, 0x4778F0, 0x477BF2, 0x467DF4,
            0x4680F6, 0x4682F8, 0x4685FA, 0x4687FB, 0x458AFC, 0x458CFD, 0x448FFE, 0x4391FE,
            0x4294FF, 0x4196FF, 0x4099FF, 0x3E9BFE, 0x3D9EFE, 0x3BA0FD, 0x3AA3FC, 0x38A5FB,
            0x37A8FA, 0x35ABF8, 0x33ADF7, 0x31AFF5, 0x2FB2F4, 0x2EB4F2, 0x2CB7F0, 0x2AB9EE,
            0x28BCEB, 0x27BEE9, 0x25C0E7, 0x23C3E4, 0x22C5E2, 0x20C7DF, 0x1FC9DD, 0x1ECBDA,
            0x1CCDD8, 0x1BD0D5, 0x1AD2D2, 0x1AD4D0, 0x19D5CD, 0x18D7CA, 0x18D9C8, 0x18DBC5,
            0x18DDC2, 0x18DEC0, 0x18E0BD, 0x19E2BB, 0x19E3B9, 0x1AE4B6, 0x1CE6B4, 0x1DE7B2,
            0x1FE9AF, 0x20EAAC, 0x22EBAA, 0x25ECA7, 0x27EEA4, 0x2AEFA1, 0x2CF09E, 0x2FF19B,
            0x32F298, 0x35F394, 0x38F491, 0x3CF58E, 0x3FF68A, 0x43F787, 0x46F884, 0x4AF880,
            0x4EF97D, 0x52FA7A, 0x55FA76, 0x59FB73, 0x5DFC6F, 0x61FC6C, 0x65FD69, 0x69FD66,
            0x6DFE62, 0x71FE5F, 0x75FE5C, 0x79FE59, 0x7DFF56, 0x80FF53, 0x84FF51, 0x88FF4E,
            0x8BFF4B, 0x8FFF49, 0x92FF47, 0x96FE44, 0x99FE42, 0x9CFE40, 0x9FFD3F, 0xA1FD3D,
            0xA4FC3C, 0xA7FC3A, 0xA9FB39, 0xACFB38, 0xAFFA37, 0xB1F936, 0xB4F836, 0xB7F735,
            0xB9F635, 0xBCF534, 0xBEF434, 0xC1F334, 0xC3F134, 0xC6F034, 0xC8EF34, 0xCBED34,
            0xCDEC34, 0xD0EA34, 0xD2E935, 0xD4E735, 0xD7E535, 0xD9E436, 0xDBE236, 0xDDE037,
            0xDFDF37, 0xE1DD37, 0xE3DB38, 0xE5D938, 0xE7D739, 0xE9D539, 0xEBD339, 0xECD13A,
            0xEECF3A, 0xEFCD3A, 0xF1CB3A, 0xF2C93A, 0xF4C73A, 0xF5C53A, 0xF6C33A, 0xF7C13A,
            0xF8BE39, 0xF9BC39, 0xFABA39, 0xFBB838, 0xFBB637, 0xFCB336, 0xFCB136, 0xFDAE35,
            0xFDAC34, 0xFEA933, 0xFEA732, 0xFEA431, 0xFEA130, 0xFE9E2F, 0xFE9B2D, 0xFE992C,
            0xFE962B, 0xFE932A, 0xFE9029, 0xFD8D27, 0xFD8A26, 0xFC8725, 0xFC8423, 0xFB8122,
            0xFB7E21, 0xFA7B1F, 0xF9781E, 0xF9751D, 0xF8721C, 0xF76F1A, 0xF66C19, 0xF56918,
            0xF46617, 0xF36315, 0xF26014, 0xF15D13, 0xF05B12, 0xEF5811, 0xED5510, 0xEC530F,
            0xEB500E, 0xEA4E0D, 0xE84B0C, 0xE7490C, 0xE5470B, 0xE4450A, 0xE2430A, 0xE14109,
            0xDF3F08, 0xDD3D08, 0xDC3B07, 0xDA3907, 0xD83706, 0xD63506, 0xD43305, 0xD23105,
            0xD02F05, 0xCE2D04, 0xCC2B04, 0xCA2A04, 0xC82803, 0xC52603, 0xC32503, 0xC12302,
            0xBE2102, 0xBC2002, 0xB91E02, 0xB71D02, 0xB41B01, 0xB21A01, 0xAF1801, 0xAC1701,
            0xA91601, 0xA71401, 0xA41301, 0xA11201, 0x9E1001, 0x9B0F01, 0x980E01, 0x950D01,
            0x920B01, 0x8E0A01, 0x8B0902, 0x880802, 0x850702, 0x810602, 0x7E0502, 0x7A0403,
        };
    }
}
