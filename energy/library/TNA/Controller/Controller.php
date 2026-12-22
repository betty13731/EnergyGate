<?php

class TNA_Controller_Controller extends Zend_Controller_Action 
{
    public function init()
    {
        parent::init();
        //$auth = Zend_Auth::getInstance();
        //if (!$auth->hasIdentity()) {
        //    $this->_redirect('/user/login');
        //}
    }
}
