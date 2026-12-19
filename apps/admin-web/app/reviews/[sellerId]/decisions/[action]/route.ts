import { NextRequest, NextResponse } from 'next/server';
import { commandSettings, commandForm, commandError, intentStore, postSession, sameLiveSession, FormFailure } from '../../../../../lib/command-server.ts';
import { commandApi } from '../../../../../lib/command-api.ts';
import { CommandWorkflow } from '../../../../../lib/command-workflow.ts';
import { CommandFailure, commandId, commands, type Command } from '../../../../../lib/command-contracts.ts';
import { sessionDeadline } from '../../../../../lib/store.ts';
export const runtime = 'nodejs';
export async function POST(request: NextRequest, { params }: { params: Promise<{ sellerId: string; action: string }> }) {
  const config = commandSettings(), { sellerId, action } = await params;
  if (!commandId(sellerId) || !['prepare', 'confirm', 'check', 'retry', 'cancel'].includes(action)) return new NextResponse('Decision information is unavailable.', { status: 404 });
  let owner: string | undefined;
  try {
    const { handle, session } = postSession(request); owner = handle;
    const workflow = new CommandWorkflow(intentStore(), commandApi(config.api, session.accessToken), handle, () => sameLiveSession(handle, session));
    const fields = action === 'prepare' ? ['command', 'reasonCode'] : ['check'].includes(action) ? ['_intent'] : ['_intent', '_confirm'];
    const form = await commandForm(request, handle, sellerId, action, fields, action !== 'prepare');
    let id = form.get('_intent') ?? '';
    if (action === 'prepare') {
      const command = form.get('command') as Command; if (!commands.includes(command)) throw new CommandFailure(400);
      id = (await workflow.prepare(sellerId, command, form.get('reasonCode')!, sessionDeadline(session))).id;
    } else {
      const value = intentStore().get(id, handle); if (!value || value.sellerId !== sellerId) throw new CommandFailure(404);
      if (action === 'cancel') { if (form.get('_confirm') !== 'discard') throw new FormFailure();
        if (!intentStore().cancel(id, handle)) return NextResponse.redirect(new URL('/reviews/' + sellerId + '/decision/' + id, config.origin), 303);
        return NextResponse.redirect(new URL('/reviews/' + sellerId + '/decision', config.origin), 303); }
      if (action === 'check') await workflow.check(id, sellerId);
      else { if (form.get('_confirm') !== 'confirm') throw new FormFailure(); await workflow.send(id, sellerId, action === 'retry'); }
    }
    return NextResponse.redirect(new URL('/reviews/' + sellerId + '/decision/' + id, config.origin), 303);
  } catch (error) { return commandError(error, owner, sellerId); }
}
